using System.Net;
using System.Text;

namespace FantasyFootball.Api.Tests;

/// <summary>
/// The "fantasypros" HTTP client of the API test host. It answers every consensus-rankings read
/// with <see cref="Json"/>, invented players and notes in the real response shape, and records
/// each request, so tests can hold the call budget.
/// </summary>
public sealed class FantasyProsStub : HttpMessageHandler
{
    private readonly List<(Uri Url, string? ApiKey)> _requests = [];

    public string Json { get; set; } = Ranking();

    /// <summary>When set, every read answers this status, as an outage or a spent quota does.</summary>
    public HttpStatusCode? Status { get; set; }

    /// <summary>Reads answer only once this completes, so a test can leave one in flight.</summary>
    public Task Answer { get; set; } = Task.CompletedTask;

    /// <summary>When set, every read ends as an <see cref="HttpClient"/> timeout does.</summary>
    public bool TimesOut { get; set; }

    public IReadOnlyList<(Uri Url, string? ApiKey)> Requests
    {
        get
        {
            lock (_requests)
                return [.. _requests];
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
            _requests.Add((request.RequestUri!, key));
        await Answer.WaitAsync(cancellationToken);
        if (TimesOut)
            throw new TaskCanceledException("Invented timeout.");
        return new HttpResponseMessage(Status ?? HttpStatusCode.OK)
        {
            Content = new StringContent(Json, Encoding.UTF8, "application/json"),
        };
    }

    /// <summary>
    /// Week 13's RB ranking: p4 (a note), a player no catalog entry matches, then p1 (no note).
    /// </summary>
    public static string Ranking() =>
        $$"""
            {
              "sport": "NFL", "type": "ww", "ranking_type_name": "Waiver Wire PPR", "year": "2026",
              "week": "13", "position_id": "RB", "scoring": "PPR", "count": 3, "limit": 10,
              "total_experts": 7, "last_updated_ts": 1796400000,
              "players": [
                {{Player(
                1,
                "Player Four",
                "00000000-0000-4000-8000-00000000000d",
                "\"Invented note about Player Four.\""
            )}},
                {{Player(
                2,
                "Nobody Atall",
                "00000000-0000-4000-8000-00000000ffff",
                "\"Invented note about nobody.\""
            )}},
                {{Player(3, "Player One", "00000000-0000-4000-8000-00000000000a", "null")}}
              ]
            }
            """;

    private static string Player(int rank, string name, string sportsdataId, string note) =>
        $$"""
            {
              "player_id": {{rank}}, "player_name": "{{name}}", "sportsdata_id": "{{sportsdataId}}",
              "player_team_id": "SF", "player_position_id": "RB",
              "player_page_url": "https://www.fantasypros.com/nfl/players/invented-{{rank}}.php",
              "player_owned_avg": 12, "rank_ecr": {{rank}}, "rank_min": "1", "rank_max": "4",
              "rank_std": "0.5", "tag": "$2", "pos_rank": "RB{{rank}}", "note": {{note}}
            }
            """;
}
