using System.Net;
using System.Text;
using FantasyFootball.Infrastructure.Providers.FantasyFootballers;

namespace FantasyFootball.Api.Tests;

/// <summary>
/// The "fantasyfootballers" HTTP client of the API test host. It answers every request with
/// <see cref="Html"/>: an invented page in the shape of the real one (the rankings embedded as
/// <c>window.tool.waiverRankings.data</c> inside a larger page), and records each request. Nothing
/// here is real Fantasy Footballers content.
/// </summary>
public sealed class FantasyFootballersStub : HttpMessageHandler
{
    private readonly List<Uri> _requests = [];

    public string Html { get; set; } = Page();

    /// <summary>When set, every read answers this status, as an outage does.</summary>
    public HttpStatusCode? Status { get; set; }

    public IReadOnlyList<Uri> Requests
    {
        get
        {
            lock (_requests)
                return [.. _requests];
        }
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        lock (_requests)
            _requests.Add(request.RequestUri!);
        return Task.FromResult(
            new HttpResponseMessage(Status ?? HttpStatusCode.OK)
            {
                Content = new StringContent(Html, Encoding.UTF8, "text/html"),
            }
        );
    }

    /// <summary>
    /// Week 13's page, rows deliberately out of consensus order and with <c>rank</c> (one
    /// analyst's own order) disagreeing with it: consensus 1 is a WR, then the RBs are
    /// Player Four, Nobody Atall, Zoé O'Fallback, Milt Thirdman III and Player One
    /// (a QB sits between the RBs, a TE last). The defenses are listed out of order too.
    /// </summary>
    public static string Page(int week = 13, string? rankings = null, string? defenses = null) =>
        Wrap(
            week,
            rankings
                ?? string.Join(
                    ",",
                    Row(7, "Player One", "SF", "RB", 7, rank: 1),
                    Row(3, "Nobody Atall", "SF", "RB", 3, rank: 2),
                    Row(1, "Player Two", "MIN", "WR", 1, rank: 9),
                    Row(4, "Zoé O'Fallback", "JAC", "RB", 4, rank: 3),
                    Row(5, "Quinn Passer", "KC", "QB", 5, rank: 4),
                    Row(2, "Player Four", "SF", "RB", 2, rank: 5),
                    Row(6, "Milt Thirdman III", "SF", "RB", 6, rank: 6),
                    Row(8, "Tad Tightend", "DET", "TE", 8, rank: 7)
                ),
            defenses
                ?? string.Join(
                    ",",
                    Row(3, "Houston Texans", "HOU", "D", 13),
                    Row(1, "Jacksonville Jaguars", "JAC", "D", 11),
                    Row(2, "Washington Commanders", "WAS", "D", 12)
                )
        );

    /// <summary>A page whose data names <paramref name="week"/> and carries these rows.</summary>
    public static string Wrap(int week, string rankings, string defenses) =>
        $$"""
            <!DOCTYPE html><html><head><title>Invented waiver rankings</title></head><body>
            <script>var other = {"week":99};</script>
            <script>
            window.tool = window.tool || {}; window.tool.waiverRankings = window.tool.waiverRankings || {}; window.tool.waiverRankings.data = {"week":{{week}},"seasonWeeks":18,"rankings":[{{rankings}}],"defenseRankings":[{{defenses}}],"allGames":[{"week":"{{week}}","home":"SF","away":"GB"}]};
            window.tool.waiverRankings.options = {"tableId":"waiver-rankings","position":"ALL","toolLocked":true};
            </script>
            </body></html>
            """;

    // A string as the page gives it, or null; anything else is passed as written.
    private static string Faab(string? low, string? high) =>
        $"\"faab_low\":{Raw(low)},\"faab_high\":{Raw(high)}";

    private static string Raw(string? value) => value is null ? "null" : $"\"{value}\"";

    /// <summary>One invented row in the real shape; every number is a string there but the consensus.</summary>
    public static string Row(
        int consensus,
        string name,
        string team,
        string position,
        int playerId,
        int rank = 1,
        string? faabLow = "0",
        string? faabHigh = "10"
    ) =>
        $$"""
            {"season":"2026","week":"13","type":"waiv_all","analyst_id":"1","player_id":"9{{playerId}}",
             "rank":"{{rank}}","name":"{{name}}","team":"{{team}}","bye_week":"10",
             "fantasy_position":"{{position}}","slug":"invented-{{playerId}}","college_player_id":null,
             "headshot":null,"team_primary_color":"000000","team_secondary_color":"FFFFFF",
             {{Faab(faabLow, faabHigh)}},"pickup_type":"","college_headshot":null,
             "avg":{{consensus}}.5,"andy":"{{rank}}","jason":"2","mike":"3","consensus":{{consensus}}}
            """;
}
