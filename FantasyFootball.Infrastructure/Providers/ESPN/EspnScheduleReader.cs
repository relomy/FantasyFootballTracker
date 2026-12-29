using System.Text.Json;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// The league schedule, its scores and current matchup period (mMatchup, mMatchupScore). Throws on a non-2xx response or a
/// payload without a schedule array.
/// </summary>
public interface IEspnScheduleReader
{
    Task<EspnSchedule> ReadAsync(int season, string leagueId, CancellationToken ct);
}

public sealed class EspnScheduleReader(IHttpClientFactory httpFactory) : IEspnScheduleReader
{
    private readonly HttpClient _http = httpFactory.CreateClient("espn");

    public async Task<EspnSchedule> ReadAsync(int season, string leagueId, CancellationToken ct)
    {
        var url =
            $"https://lm-api-reads.fantasy.espn.com/apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}?view=mMatchup&view=mMatchupScore";
        using var res = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        res.EnsureSuccessStatusCode();

        await using var stream = await res.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return Parse(doc.RootElement, leagueId);
    }

    // A missing or malformed schedule is a failed load, never a season with no pairings
    // (docs/adr/0004). The league's matchup period sits in the payload's status.
    private static EspnSchedule Parse(JsonElement root, string leagueId)
    {
        if (
            !root.TryGetProperty("schedule", out var scheduleNode)
            || scheduleNode.ValueKind != JsonValueKind.Array
        )
        {
            throw new JsonException(
                $"ESPN mMatchup payload for league {leagueId} has no schedule array."
            );
        }

        return new EspnSchedule
        {
            CurrentMatchupPeriod =
                root.TryGetProperty("status", out var status)
                && TryGetInt(status, "currentMatchupPeriod") is { } period
                    ? period
                    : null,
            Entries = scheduleNode
                .EnumerateArray()
                .Select(node => new EspnScheduleEntry
                {
                    MatchupPeriodId = TryGetInt(node, "matchupPeriodId") ?? 0,
                    HomeTeamId = TeamIdOf(node, "home"),
                    AwayTeamId = TeamIdOf(node, "away"),
                    HomePoints = PointsOf(node, "home"),
                    AwayPoints = PointsOf(node, "away"),
                    Winner = WinnerOf(node),
                })
                .ToList(),
        };
    }

    private static int? TeamIdOf(JsonElement entry, string side) =>
        entry.TryGetProperty(side, out var node) && node.ValueKind == JsonValueKind.Object
            ? TryGetInt(node, "teamId")
            : null;

    private static string? WinnerOf(JsonElement entry) =>
        entry.TryGetProperty("winner", out var winner) && winner.ValueKind == JsonValueKind.String
            ? winner.GetString()
            : null;

    // A score ESPN garbles is unknown; it never fails the pairing.
    private static EspnSidePoints PointsOf(JsonElement entry, string side) =>
        entry.TryGetProperty(side, out var node) && node.ValueKind == JsonValueKind.Object
            ? new(TryGetDecimal(node, "totalPoints"), TryGetDecimal(node, "totalPointsLive"))
            : default;

    private static decimal? TryGetDecimal(JsonElement node, string name) =>
        node.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetDecimal(out var number)
            ? number
            : null;

    private static int? TryGetInt(JsonElement node, string name) =>
        node.TryGetProperty(name, out var value) && value.TryGetInt32(out var number)
            ? number
            : null;
}
