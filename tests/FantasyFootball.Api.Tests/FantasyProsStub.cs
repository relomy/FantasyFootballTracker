using System.Diagnostics;
using System.Net;
using System.Text;

namespace FantasyFootball.Api.Tests;

/// <summary>
/// The "fantasypros" HTTP client of the API test host. It answers the RB ranking with
/// <see cref="Json"/> and every other position from <see cref="Others"/> (DST by default),
/// invented players and notes in the real response shape, and records each request, so tests can
/// hold the call budget.
/// </summary>
public sealed class FantasyProsStub : HttpMessageHandler
{
    private readonly List<(Uri Url, string? ApiKey)> _requests = [];

    public string Json { get; set; } = Ranking();

    /// <summary>The answers for the other positions; one with none here ranks nobody.</summary>
    public Dictionary<string, string> Others { get; } = new() { ["DST"] = DstRanking() };

    /// <summary>When set, every read answers this status, as an outage or a spent quota does.</summary>
    public HttpStatusCode? Status { get; set; }

    /// <summary>Reads answer only once this completes, so a test can leave one in flight.</summary>
    public Task Answer { get; set; } = Task.CompletedTask;

    /// <summary>When set, every read ends as an <see cref="HttpClient"/> timeout does.</summary>
    public bool TimesOut { get; set; }

    /// <summary>Told each request's position before it is answered.</summary>
    public Action<string>? Requested { get; set; }

    public IReadOnlyList<(Uri Url, string? ApiKey)> Requests
    {
        get
        {
            lock (_requests)
                return [.. _requests];
        }
    }

    /// <summary>The position each request asked for, in the order they arrived.</summary>
    public IReadOnlyList<string> RequestedPositions => [.. Requests.Select(r => PositionOf(r.Url))];

    private static string PositionOf(Uri url) => url.Query.Split("&position=")[1].Split('&')[0];

    private readonly List<long> _receivedAt = [];

    /// <summary><see cref="Stopwatch"/> timestamps of the requests, in real time.</summary>
    public IReadOnlyList<long> ReceivedAt
    {
        get
        {
            lock (_requests)
                return [.. _receivedAt];
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var key = request.Headers.TryGetValues("x-api-key", out var values)
            ? string.Join(",", values)
            : null;
        lock (_requests)
        {
            _requests.Add((request.RequestUri!, key));
            _receivedAt.Add(Stopwatch.GetTimestamp());
        }
        Requested?.Invoke(PositionOf(request.RequestUri!));
        await Answer.WaitAsync(cancellationToken);
        if (TimesOut)
            throw new TaskCanceledException("Invented timeout.");
        return new HttpResponseMessage(Status ?? HttpStatusCode.OK)
        {
            Content = new StringContent(
                AnswerFor(PositionOf(request.RequestUri!)),
                Encoding.UTF8,
                "application/json"
            ),
        };
    }

    private string AnswerFor(string position) =>
        position == "RB"
            ? Json
            : Others.GetValueOrDefault(position, """{ "week": "13", "count": 0, "players": [] }""");

    /// <summary>
    /// Week 13's RB ranking: p4 (a note), a player no catalog entry matches, then p1 (no note).
    /// </summary>
    public static string Ranking() =>
        Capped(
            "RB",
            12,
            Player(
                1,
                "Player Four",
                "00000000-0000-4000-8000-00000000000d",
                note: "Invented note about Player Four."
            ),
            Player(
                2,
                "Nobody Atall",
                "00000000-0000-4000-8000-00000000ffff",
                note: "Invented note about nobody."
            ),
            Player(3, "Player One", "00000000-0000-4000-8000-00000000000a")
        );

    /// <summary>Week 13's DST ranking, in FantasyPros' team codes: Jacksonville, Washington, Houston.</summary>
    public static string DstRanking() =>
        List(
            "DST",
            Player(1, "Jacksonville Jaguars", null, "JAC", "DST"),
            Player(2, "Washington Commanders", null, "WSH", "DST"),
            Player(3, "Houston Texans", null, "HOU", "DST")
        );

    /// <summary>A ranking payload of <paramref name="players"/>, in order.</summary>
    public static string List(string position, params string[] players) =>
        Capped(position, players.Length, players);

    /// <summary>As <see cref="List"/>, of a ranking <paramref name="count"/> players long.</summary>
    private static string Capped(string position, int count, params string[] players) =>
        $$"""
            {
              "sport": "NFL", "type": "Waiver Wire PPR", "ranking_type_name": "waiver", "year": "2026",
              "week": "13", "position_id": "{{position}}", "scoring": "PPR",
              "count": {{count}}, "limit": 10, "total_experts": 7,
              "last_updated_ts": 1796400000,
              "players": [ {{string.Join(",", players)}} ]
            }
            """;

    public static string Player(
        int rank,
        string name,
        string? sportsdataId,
        string team = "SF",
        string position = "RB",
        string? note = null
    ) =>
        $$"""
            {
              "player_id": {{rank}}, "player_name": "{{name}}",
              "sportsdata_id": {{Quoted(sportsdataId)}},
              "player_team_id": "{{team}}", "player_position_id": "{{position}}",
              "player_page_url": "https://www.fantasypros.com/nfl/players/invented-{{rank}}.php",
              "player_owned_avg": 12.5, "rank_ecr": {{rank}}, "rank_min": "1", "rank_max": "4",
              "rank_std": "0.5", "tag": "$2", "pos_rank": "{{position}}{{rank}}",
              "note": {{Quoted(note)}}
            }
            """;

    private static string Quoted(string? value) => value is null ? "null" : $"\"{value}\"";
}
