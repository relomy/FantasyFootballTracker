using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using FantasyFootball.Application.WaiverRanks;
using FantasyFootball.Infrastructure.Caching;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using FantasyFootball.Infrastructure.WaiverRanks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.FantasyPros;

/// <summary>
/// FantasyPros' weekly consensus Waiver rankings (v2, type WW, PPR), read through the
/// <see cref="ClientName"/> HTTP client: the Expert panel feed of <see cref="ExpertPanel.FantasyPros"/>.
/// The free tier answers one position per call, 10 players at most, and the daily quota is small
/// (docs/adr/0006). Calls go out one at a time, <see cref="CallSpacing"/> after the one before it
/// ended or its turn came, whichever is later, because FantasyPros allows one a second and a
/// refused call would be replayed all the same.
/// </summary>
public sealed class FantasyProsFeed(
    IHttpClientFactory http,
    IOptions<FantasyProsOptions> options,
    TimeProvider clock,
    ILogger<FantasyProsFeed> logger
) : IExpertPanelFeed
{
    public const string ClientName = "fantasypros";

    private static readonly TimeSpan CallSpacing = TimeSpan.FromSeconds(1.1);

    private static readonly JsonSerializerOptions Json = new()
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private readonly Lock _gate = new();
    private DateTimeOffset _nextCallAt; // guarded by _gate

    ExpertPanel IExpertPanelFeed.Panel => ExpertPanel.FantasyPros;

    // False without an API key; then nothing may call FantasyPros.
    bool IExpertPanelFeed.IsConfigured => !string.IsNullOrWhiteSpace(options.Value.ApiKey);

    async Task<IReadOnlyDictionary<string, PositionOutcome>> IExpertPanelFeed.ReadWeekAsync(
        SleeperSeasonWeek week
    )
    {
        // One call at a time, each timed from where the one before it really got to, so a late call
        // pushes the rest back instead of closing the gap to them.
        var outcomes = new Dictionary<string, PositionOutcome>();
        foreach (var position in WaiverPositions.All)
        {
            await WaitForTurnAsync().ConfigureAwait(false);
            try
            {
                outcomes[position] = await ReadAsync(week, position).ConfigureAwait(false);
            }
            finally
            {
                CallDone();
            }
        }
        return outcomes;
    }

    /// <summary>
    /// Returns once the call's turn has come. The turn is booked first, so concurrent readers
    /// queue in order, and <see cref="CallDone"/> pushes the next one back, so the spacing runs
    /// from where the last call really got to, not from the time it was due.
    /// </summary>
    private async Task WaitForTurnAsync()
    {
        TimeSpan wait;
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            var at = _nextCallAt > now ? _nextCallAt : now;
            _nextCallAt = at + CallSpacing;
            wait = at - now;
        }
        await Task.Delay(wait, clock).ConfigureAwait(false);
    }

    /// <summary>A call has ended, however late it was sent: the next may start a spacing later.</summary>
    private void CallDone()
    {
        lock (_gate)
        {
            var earliest = clock.GetUtcNow() + CallSpacing;
            if (_nextCallAt < earliest)
                _nextCallAt = earliest;
        }
    }

    private async Task<PositionOutcome> ReadAsync(SleeperSeasonWeek week, string position)
    {
        try
        {
            return await ReadTimeout
                .AsFailureAsync(
                    () => LoadAsync(week, position),
                    $"the FantasyPros {position} ranking",
                    CancellationToken.None
                )
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "The FantasyPros {Position} ranking could not be read.",
                position
            );
            return new PositionOutcome.Unavailable();
        }
    }

    private async Task<PositionOutcome> LoadAsync(SleeperSeasonWeek week, string position)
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
            return new PositionOutcome.NotPublished();
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        var payload =
            await JsonSerializer
                .DeserializeAsync<FantasyProsPayload>(stream, Json)
                .ConfigureAwait(false)
            ?? throw new JsonException("The FantasyPros payload is empty.");
        // Another week's list is no ranking for this one.
        return payload.Week == week.Week.ToString(CultureInfo.InvariantCulture)
            ? new PositionOutcome.Ranked(payload.Count, [.. payload.Players.Select(ToRanked)])
            : new PositionOutcome.NotPublished();
    }

    // The feed sends HTML entities in notes.
    private static RankedPlayer ToRanked(FantasyProsPlayer p) =>
        new(
            p.Name,
            p.TeamId,
            p.PositionId,
            p.PosRank,
            WebUtility.HtmlDecode(p.Note),
            p.PlayerPageUrl,
            p.SportsdataId
        );
}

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
