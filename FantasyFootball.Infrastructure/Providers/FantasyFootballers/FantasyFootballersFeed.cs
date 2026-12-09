using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FantasyFootball.Application.WaiverRanks;
using FantasyFootball.Infrastructure.Caching;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using FantasyFootball.Infrastructure.WaiverRanks;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Providers.FantasyFootballers;

/// <summary>
/// The Fantasy Footballers' public Waiver Wire Rankings page, read through the
/// <see cref="ClientName"/> HTTP client: the Expert panel feed of
/// <see cref="ExpertPanel.FantasyFootballers"/>. The page embeds the whole week as JSON
/// (<c>window.tool.waiverRankings.data</c>), so one fetch answers every position; it needs no key.
/// The panel's order is <c>consensus</c>: <c>rank</c> is one analyst's own, and is never read.
/// Players carry no ids, so they join by name (docs/adr/0006 amendment). A page that cannot be read
/// is <see cref="PositionOutcome.Unavailable"/>, and another week's is not published.
/// </summary>
public sealed class FantasyFootballersFeed(
    IHttpClientFactory http,
    ILogger<FantasyFootballersFeed> logger
) : IExpertPanelFeed
{
    public const string ClientName = "fantasyfootballers";

    private const string DataAssignment = "window.tool.waiverRankings.data =";

    private static readonly JsonSerializerOptions Json = new()
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    ExpertPanel IExpertPanelFeed.Panel => ExpertPanel.FantasyFootballers;

    // The page is public: nothing to set up.
    bool IExpertPanelFeed.IsConfigured => true;

    async Task<IReadOnlyDictionary<string, PositionOutcome>> IExpertPanelFeed.ReadWeekAsync(
        SleeperSeasonWeek week
    )
    {
        PositionOutcome rb;
        try
        {
            rb = await ReadTimeout
                .AsFailureAsync(
                    () => LoadAsync(week),
                    "the Fantasy Footballers page",
                    CancellationToken.None
                )
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The Fantasy Footballers page could not be read.");
            return Every(new PositionOutcome.Unavailable());
        }
        // Only RB is read so far; the other positions have no ranking to show.
        return WaiverPositions.All.ToDictionary(
            p => p,
            p => p == "RB" ? rb : new PositionOutcome.NotPublished()
        );
    }

    // One page answers every position alike when it cannot be read.
    private static Dictionary<string, PositionOutcome> Every(PositionOutcome outcome) =>
        WaiverPositions.All.ToDictionary(p => p, _ => outcome);

    private async Task<PositionOutcome> LoadAsync(SleeperSeasonWeek week)
    {
        using var client = http.CreateClient(ClientName);
        var html = await client
            .GetStringAsync($"https://www.thefantasyfootballers.com/fantasy-football-waivers/")
            .ConfigureAwait(false);
        var page = ReadData(html);
        if (page.Week != week.Week)
            return new PositionOutcome.NotPublished(); // another week's list is no ranking for this one
        PanelRow[] rbs =
        [
            .. page.Rankings.Where(r => r.FantasyPosition == "RB").OrderBy(r => r.Consensus),
        ];
        return new PositionOutcome.Ranked(
            rbs.Length,
            [.. rbs.Select((r, i) => ToRanked(r, $"RB{i + 1}"))]
        );
    }

    // The JSON value after the assignment; the rest of the page is not JSON.
    private static PanelData ReadData(string html)
    {
        var at = html.IndexOf(DataAssignment, StringComparison.Ordinal);
        if (at < 0)
            throw new JsonException("The page embeds no waiver rankings data.");
        var bytes = Encoding.UTF8.GetBytes(html[(at + DataAssignment.Length)..]);
        var reader = new Utf8JsonReader(bytes);
        return JsonSerializer.Deserialize<PanelData>(ref reader, Json)
            ?? throw new JsonException("The waiver rankings data is empty.");
    }

    private static RankedPlayer ToRanked(PanelRow row, string posRank) =>
        new(row.Name, row.Team, row.FantasyPosition, posRank, null, null, null);
}

/// <summary>Only the fields the Waiver ranks use; the page's others are never read.</summary>
internal sealed record PanelData(
    [property: JsonPropertyName("week")] int Week,
    [property: JsonPropertyName("rankings")] IReadOnlyList<PanelRow> Rankings
);

internal sealed record PanelRow(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("team")] string Team,
    [property: JsonPropertyName("fantasy_position")] string FantasyPosition,
    [property: JsonPropertyName("consensus")] int Consensus
);
