using System.Net;
using System.Text;
using System.Text.Json;

namespace FantasyFootball.Api.Tests;

/// <summary>
/// The "Sleeper" HTTP client of the API test host, so the real Sleeper waiver status lookup and
/// schedule signal run against it: the players catalog, the NFL state, every league (with
/// <see cref="Settings"/>), each league's transaction rounds and the NFL schedule. By default it is
/// the off-season, with weekly waivers and no transactions, so a player on no roster in a Sleeper
/// league is a Free agent. Anything else answers 404.
/// </summary>
public sealed class SleeperApiStub(string playersJson) : HttpMessageHandler
{
    public string State { get; set; } =
        """{ "season_type":"off", "week":1, "leg":1, "season":"2026", "league_season":"2026" }""";

    /// <summary>When set, the NFL state read ends as an <see cref="HttpClient"/> timeout does.</summary>
    public bool StateTimesOut { get; set; }

    /// <summary>Every league's <c>settings</c> object.</summary>
    public string Settings { get; set; } =
        """{ "waiver_clear_days":2, "waiver_day_of_week":2, "daily_waivers":0 }""";

    /// <summary>"{league}:{round}" → that round's transactions; any other round is empty.</summary>
    public Dictionary<string, string> Transactions { get; } = new(StringComparer.Ordinal);

    /// <summary>When set, every transaction round answers this status, as an outage does.</summary>
    public HttpStatusCode? TransactionsStatus { get; set; }

    /// <summary>The 2026 regular-season schedule; null answers 404.</summary>
    public string? Schedule { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var path = (request.RequestUri?.AbsolutePath ?? "").Trim('/').Split('/');
        if (StateTimesOut && path is ["v1", "state", "nfl"])
            throw new TaskCanceledException("Invented timeout.");
        var (status, json) = path switch
        {
            ["v1", "players", "nfl"] => (HttpStatusCode.OK, playersJson),
            ["v1", "state", "nfl"] => (HttpStatusCode.OK, State),
            ["v1", "league", var id] => (HttpStatusCode.OK, League(id)),
            ["v1", "league", var id, "transactions", var round] => Round($"{id}:{round}"),
            ["schedule", "nfl", "regular", "2026"] when Schedule is not null => (
                HttpStatusCode.OK,
                Schedule
            ),
            _ => (HttpStatusCode.NotFound, "{}"),
        };
        return Task.FromResult(
            new HttpResponseMessage(status)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            }
        );
    }

    private string League(string id) =>
        $$"""{ "league_id":{{JsonSerializer.Serialize(id)}}, "name":"Test League", "season":2026, "sport":"nfl", "settings":{{Settings}} }""";

    private (HttpStatusCode, string) Round(string key) =>
        TransactionsStatus is { } status
            ? (status, "{}")
            : (HttpStatusCode.OK, Transactions.GetValueOrDefault(key, "[]"));
}
