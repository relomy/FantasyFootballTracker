using System.Text.Json;
using System.Text.Json.Serialization;
using FantasyFootball.Application.Errors;
using FantasyFootball.Infrastructure.Caching;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.FantasyPros;

/// <summary>
/// FantasyPros' weekly consensus Waiver rankings (v2, type WW, PPR), read through the
/// <see cref="ClientName"/> HTTP client. The daily quota is small, so each (season, week,
/// position) is attempted at most once per <see cref="RefreshAfter"/>: the attempt itself is
/// kept, so concurrent callers share it, a failure is replayed rather than retried, and a caller
/// who cancels does not abandon it. Calls start <see cref="CallSpacing"/> apart, because
/// FantasyPros allows one a second and a refused call would be replayed all the same.
/// </summary>
public sealed class FantasyProsRankings(
    IHttpClientFactory http,
    IOptions<FantasyProsOptions> options,
    TimeProvider clock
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

    private readonly TtlCache<Task<FantasyProsRanking>> _attempts = new(clock);
    private readonly Lock _gate = new();
    private DateTimeOffset _nextCallAt; // guarded by _gate

    internal Task<FantasyProsRanking> GetAsync(
        SleeperSeasonWeek week,
        string position,
        CancellationToken ct
    )
    {
        if (options.Value.ApiKey is not { Length: > 0 } apiKey)
            throw new ProviderUnavailableException("No FantasyPros API key is configured.");

        var key = $"{week.Season}:{week.Week}:{position}";
        lock (_gate)
        {
            if (!_attempts.TryGet(key, out var attempt))
            {
                attempt = FetchAsync(week, position, apiKey, TakeCallSlot());
                _attempts.Set(key, attempt, RefreshAfter);
            }
            return attempt.WaitAsync(ct);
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

    private async Task<FantasyProsRanking> FetchAsync(
        SleeperSeasonWeek week,
        string position,
        string apiKey,
        TimeSpan wait
    )
    {
        await Task.Delay(wait, clock).ConfigureAwait(false);
        try
        {
            return await ReadTimeout
                .AsFailureAsync(
                    () => LoadAsync(week, position, apiKey),
                    $"the FantasyPros {position} ranking",
                    CancellationToken.None
                )
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new ProviderUnavailableException(
                $"The FantasyPros {position} ranking could not be read.",
                ex
            );
        }
    }

    private async Task<FantasyProsRanking> LoadAsync(
        SleeperSeasonWeek week,
        string position,
        string apiKey
    )
    {
        var url =
            $"https://api.fantasypros.com/public/v2/json/nfl/{week.Season}/consensus-rankings"
            + $"?type=WW&week={week.Week}&position={position}&scoring=PPR";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("x-api-key", apiKey);
        using var client = http.CreateClient(ClientName);
        using var response = await client.SendAsync(request).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        var payload =
            await JsonSerializer
                .DeserializeAsync<FantasyProsPayload>(stream, Json)
                .ConfigureAwait(false)
            ?? throw new JsonException("The FantasyPros payload is empty.");
        return new FantasyProsRanking(clock.GetUtcNow(), payload.Count, payload.Players);
    }
}

internal sealed record FantasyProsRanking(
    DateTimeOffset FetchedAtUtc,
    int Count,
    IReadOnlyList<FantasyProsPlayer> Players
);

/// <summary><c>count</c> is the whole ranking's size; the free tier sends only its first 10.</summary>
internal sealed record FantasyProsPayload(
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
