using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using FantasyFootball.Application.WaiverRanks;
using FantasyFootball.Infrastructure.Caching;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.FantasyPros;

/// <summary>
/// FantasyPros' weekly consensus Waiver rankings (v2, type WW, PPR), read through the
/// <see cref="ClientName"/> HTTP client. The daily quota is small, so each (season, week,
/// position) is attempted at most once per <see cref="RefreshAfter"/>: the attempt itself is
/// kept, so concurrent callers share it, a failure is replayed rather than retried, and a caller
/// who cancels does not abandon it. A failed attempt answers with the last good copy, marked
/// stale (docs/adr/0006). Calls start <see cref="CallSpacing"/> apart, because FantasyPros allows
/// one a second and a refused call would be replayed all the same.
/// </summary>
public sealed class FantasyProsRankings(
    IHttpClientFactory http,
    IOptions<FantasyProsOptions> options,
    TimeProvider clock,
    ILogger<FantasyProsRankings> logger
)
{
    public const string ClientName = "fantasypros";

    public static readonly TimeSpan RefreshAfter = TimeSpan.FromHours(6);

    private static readonly TimeSpan CallSpacing = TimeSpan.FromSeconds(1.1);

    private static readonly JsonSerializerOptions Json = new()
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private readonly Dictionary<
        string,
        (Task<FantasyProsRead> Read, DateTimeOffset Until)
    > _attempts = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private DateTimeOffset _nextCallAt; // guarded by _gate

    /// <summary>False without an API key; then nothing may call FantasyPros.</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.Value.ApiKey);

    internal Task<FantasyProsRead> GetAsync(
        SleeperSeasonWeek week,
        string position,
        CancellationToken ct
    )
    {
        var key = $"{week.Season}:{week.Week}:{position}";
        lock (_gate)
        {
            var known = _attempts.TryGetValue(key, out var attempt);
            if (!known || clock.GetUtcNow() >= attempt.Until)
            {
                var previous = known ? attempt.Read : null;
                var read = AttemptAsync(previous, week, position, TakeCallSlot());
                attempt = (read, clock.GetUtcNow() + RefreshAfter);
                _attempts[key] = attempt;
            }
            return attempt.Read.WaitAsync(ct);
        }
    }

    /// <summary>How long the next call must wait for its turn. Call only under the gate.</summary>
    private TimeSpan TakeCallSlot()
    {
        var now = clock.GetUtcNow();
        var at = _nextCallAt > now ? _nextCallAt : now;
        _nextCallAt = at + CallSpacing;
        return at - now;
    }

    private async Task<FantasyProsRead> AttemptAsync(
        Task<FantasyProsRead>? previous,
        SleeperSeasonWeek week,
        string position,
        TimeSpan wait
    )
    {
        var lastGood = previous is null ? null : (await previous.ConfigureAwait(false)).Ranking;
        await Task.Delay(wait, clock).ConfigureAwait(false);
        try
        {
            var ranking = await ReadTimeout
                .AsFailureAsync(
                    () => LoadAsync(week, position),
                    $"the FantasyPros {position} ranking",
                    CancellationToken.None
                )
                .ConfigureAwait(false);
            return new FantasyProsRead(ranking, IsStale: false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "The FantasyPros {Position} ranking could not be read.",
                position
            );
            return new FantasyProsRead(lastGood, IsStale: lastGood is not null);
        }
    }

    private async Task<FantasyProsRanking> LoadAsync(SleeperSeasonWeek week, string position)
    {
        var url =
            $"https://api.fantasypros.com/public/v2/json/nfl/{week.Season}/consensus-rankings"
            + $"?type=WW&week={week.Week}&position={position}&scoring=PPR";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("x-api-key", options.Value.ApiKey);
        using var client = http.CreateClient(ClientName);
        using var response = await client.SendAsync(request).ConfigureAwait(false);
        // No ranking for the week: an answer, not a failure.
        if (response.StatusCode == HttpStatusCode.NotFound)
            return NoRanking();
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        var payload =
            await JsonSerializer
                .DeserializeAsync<FantasyProsPayload>(stream, Json)
                .ConfigureAwait(false)
            ?? throw new JsonException("The FantasyPros payload is empty.");
        // Another week's list is no ranking for this one.
        return payload.Week == week.Week.ToString(CultureInfo.InvariantCulture)
            ? new FantasyProsRanking(clock.GetUtcNow(), payload.Count, payload.Players)
            : NoRanking();
    }

    private FantasyProsRanking NoRanking() => new(clock.GetUtcNow(), 0, []);
}

/// <summary>
/// The latest attempt's answer. <paramref name="Ranking"/> is null when it failed with no good
/// copy; <paramref name="IsStale"/> when it failed and this is an earlier one.
/// </summary>
internal sealed record FantasyProsRead(FantasyProsRanking? Ranking, bool IsStale)
{
    // An earlier copy that ranked nobody is old news: it says nothing about now.
    public WaiverRankingState State =>
        this switch
        {
            { Ranking.Players.Count: > 0 } => WaiverRankingState.Ready,
            { Ranking: not null, IsStale: false } => WaiverRankingState.NotPublished,
            _ => WaiverRankingState.Unavailable,
        };
}

internal sealed record FantasyProsRanking(
    DateTimeOffset FetchedAtUtc,
    int TotalRanked,
    IReadOnlyList<FantasyProsPlayer> Players
);

/// <summary><c>count</c> is the whole ranking's size; the free tier sends only its first 10.</summary>
internal sealed record FantasyProsPayload(
    [property: JsonPropertyName("week")] string Week,
    [property: JsonPropertyName("count")] int Count,
    [property: JsonPropertyName("players")] IReadOnlyList<FantasyProsPlayer> Players
);

/// <summary>Only the fields the Waiver ranks use; the payload's others are never read.</summary>
internal sealed record FantasyProsPlayer(
    [property: JsonPropertyName("player_name")] string Name,
    [property: JsonPropertyName("player_team_id")] string TeamId,
    [property: JsonPropertyName("player_position_id")] string PositionId,
    [property: JsonPropertyName("pos_rank")] string PosRank,
    [property: JsonPropertyName("player_page_url")] string PlayerPageUrl,
    [property: JsonPropertyName("sportsdata_id")] string? SportsdataId = null,
    [property: JsonPropertyName("note")] string? Note = null
);
