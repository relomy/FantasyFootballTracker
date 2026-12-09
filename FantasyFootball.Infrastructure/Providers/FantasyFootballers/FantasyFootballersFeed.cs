using System.Globalization;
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
/// Team defenses are a separate list there (<c>defenseRankings</c>), joined by team code.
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
        try
        {
            return await ReadTimeout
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
            return AllPositions(new PositionOutcome.Unavailable());
        }
    }

    // One page answers every position alike when it cannot be read.
    private static Dictionary<string, PositionOutcome> AllPositions(PositionOutcome outcome) =>
        WaiverPositions.All.ToDictionary(p => p, _ => outcome);

    private async Task<IReadOnlyDictionary<string, PositionOutcome>> LoadAsync(
        SleeperSeasonWeek week
    )
    {
        using var client = http.CreateClient(ClientName);
        // The client's BaseAddress is the page (WaiverRanksRegistration): an empty path is the page.
        var html = await client.GetStringAsync(string.Empty).ConfigureAwait(false);
        var page = ReadData(html);
        if (page.Week != week.Week)
            return AllPositions(new PositionOutcome.NotPublished()); // another week's list is no ranking for this one
        return WaiverPositions.All.ToDictionary(p => p, p => Rank(p, page));
    }

    // The position's players in consensus order, each numbered among them: the page's overall list
    // holds every position but defenses, which have their own list.
    private static PositionOutcome Rank(string position, PanelData page)
    {
        var rows = position == "DST" ? page.DefenseRankings : page.Rankings;
        PanelRow[] ranked =
        [
            .. rows.Where(r => position == "DST" || r.FantasyPosition == position)
                .OrderBy(r => r.Consensus),
        ];
        return new PositionOutcome.Ranked(
            ranked.Length,
            [.. ranked.Select((r, i) => ToRanked(r, position, $"{position}{i + 1}"))]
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

    private static RankedPlayer ToRanked(PanelRow row, string position, string posRank) =>
        new(row.Name, row.Team, position, posRank, null, null, null, FaabOf(row));

    // The page gives each bound as a number, as text ("0", "15") or null. A pair that is missing or
    // cannot be read is no range, and never costs the player their place in the list.
    private static FaabRangeDto? FaabOf(PanelRow row) =>
        BoundOf(row.FaabLow) is { } low && BoundOf(row.FaabHigh) is { } high && low <= high
            ? new FaabRangeDto(low, high)
            : null;

    // ToString is a string's text and a number's own digits.
    private static decimal? BoundOf(JsonElement? value) =>
        value is { ValueKind: JsonValueKind.Number or JsonValueKind.String } bound
            ? ParseBound(bound.ToString())
            : null;

    // A bound is a plain decimal, as text or as the number's own digits.
    private static decimal? ParseBound(string? text) =>
        decimal.TryParse(
            text,
            NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out var bound
        )
            ? bound
            : null;
}

/// <summary>Only the fields the Waiver ranks use; the page's others are never read.</summary>
internal sealed record PanelData(
    [property: JsonPropertyName("week")] int Week,
    [property: JsonPropertyName("rankings")] IReadOnlyList<PanelRow> Rankings,
    [property: JsonPropertyName("defenseRankings")] IReadOnlyList<PanelRow> DefenseRankings
);

internal sealed record PanelRow(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("team")] string Team,
    [property: JsonPropertyName("fantasy_position")] string FantasyPosition,
    [property: JsonPropertyName("consensus")] int Consensus,
    [property: JsonPropertyName("faab_low")] JsonElement? FaabLow = null,
    [property: JsonPropertyName("faab_high")] JsonElement? FaabHigh = null
);
