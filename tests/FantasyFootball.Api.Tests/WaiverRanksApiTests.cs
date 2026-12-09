using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace FantasyFootball.Api.Tests;

// The real Waiver ranks module behind GET /api/waiver-ranks. Only the outside world is stubbed:
// FantasyPros, Sleeper, the league providers and the clock, set to Saturday Dec 5 2026 12:00
// Pacific in week 13, a free-agent day in the leagues' Mon-Fri daily waivers.
public sealed partial class WaiverRanksApiTests
{
    private static readonly DateTimeOffset Saturday = new(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);

    // p4 dropped Thursday Dec 3, 10:00 Pacific.
    private const string P4Dropped = """
        [ { "type":"free_agent", "status":"complete", "leg":13, "adds":null, "drops":{ "p4":1 },
            "roster_ids":[1], "created":1796320800000, "status_updated":1796320800000 } ]
        """;

    private sealed class Host : IAsyncDisposable
    {
        private readonly WebApplicationFactory<Program> _configured;

        public Host(string? apiKey = "test-key", string leagues = "L1")
        {
            Stubs = new ApiTestFactory { Clock = Clock };
            Stubs.SleeperApi.State =
                """{ "season_type":"regular", "week":13, "leg":13, "season":"2026", "league_season":"2026" }""";
            Stubs.SleeperApi.Settings =
                """{ "waiver_type":2, "waiver_clear_days":2, "waiver_day_of_week":2, "daily_waivers":1, "daily_waivers_hour":0, "daily_waivers_days":1364 }""";
            Stubs.SleeperApi.Schedule =
                """[ { "status":"pre_game", "date":"2026-12-06", "home":"SF", "away":"GB", "week":13, "game_id":"1" } ]""";
            var settings = new Dictionary<string, string?> { ["FantasyPros:ApiKey"] = apiKey };
            foreach (var (i, league) in leagues.Split(',').Index())
                settings[$"Leagues:sleeper:{i}"] = league;
            _configured = Stubs.WithWebHostBuilder(b =>
                b.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(settings))
            );
            Client = _configured.CreateClient();
        }

        public SettableClock Clock { get; } = new(Saturday);
        public ApiTestFactory Stubs { get; }
        public HttpClient Client { get; }

        public Task<HttpResponseMessage> GetAsync() => Client.GetAsync("/api/waiver-ranks");

        public async Task<JsonElement> ReadAsync()
        {
            using var response = await GetAsync();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await _configured.DisposeAsync();
            await Stubs.DisposeAsync();
        }
    }

    private static JsonElement[] Entries(JsonElement body, string position) =>
        [
            .. body.GetProperty("positions")
                .EnumerateArray()
                .Single(p => p.GetProperty("position").GetString() == position)
                .GetProperty("entries")
                .EnumerateArray(),
        ];

    private static JsonElement[] Rbs(JsonElement body) => Entries(body, "RB");

    // The positions asked of FantasyPros, one per call; sorted, as the calls run together.
    private static string[] Fetched(Host host) =>
        [
            .. host
                .Stubs.FantasyPros.Requests.Select(r =>
                    r.Url.Query.Split("position=")[1].Split('&')[0]
                )
                .Order(),
        ];

    private static string[] Strings(IEnumerable<JsonElement> entries, string property) =>
        [.. entries.Select(e => e.GetProperty(property).GetString()!)];

    private static string Availability(JsonElement entry, string leagueId) =>
        entry
            .GetProperty("leagues")
            .EnumerateArray()
            .Single(l => l.GetProperty("leagueId").GetString() == leagueId)
            .GetProperty("leagueAvailability")
            .GetRawText();

    [Fact]
    public async Task This_weeks_rankings_are_ready_in_waiver_rank_order()
    {
        await using var host = new Host();

        var body = await host.ReadAsync();

        Assert.Equal("ready", body.GetProperty("state").GetString());
        Assert.Equal(13, body.GetProperty("week").GetInt32());
        Assert.Equal(Saturday, body.GetProperty("lastUpdatedUtc").GetDateTimeOffset());
        var entries = Rbs(body);
        Assert.Equal(["RB1", "RB2", "RB3"], Strings(entries, "waiverRank"));
        var player = entries[0].GetProperty("player");
        Assert.Equal("p4", player.GetProperty("playerId").GetString());
        Assert.Equal("Player Four", player.GetProperty("fullName").GetString());
        Assert.Equal("SF", player.GetProperty("nflTeam").GetString());

        Assert.Equal(["DST", "RB"], Fetched(host));
        var request = host.Stubs.FantasyPros.Requests.Single(r => r.Url.Query.Contains("RB"));
        Assert.Equal(
            "https://api.fantasypros.com/public/v2/json/nfl/2026/consensus-rankings?type=WW&week=13&position=RB&scoring=PPR",
            request.Url.AbsoluteUri
        );
        Assert.All(host.Stubs.FantasyPros.Requests, r => Assert.Equal("test-key", r.ApiKey));
    }

    [Fact]
    public async Task An_entry_carries_the_expert_note_and_player_page_and_nothing_unshown()
    {
        await using var host = new Host();

        var entries = Rbs(await host.ReadAsync());

        Assert.Equal(
            "Invented note about Player Four.",
            entries[0].GetProperty("expertNote").GetString()
        );
        Assert.Equal(
            "https://www.fantasypros.com/nfl/players/invented-1.php",
            entries[0].GetProperty("playerPageUrl").GetString()
        );
        // No tag, rank spread or FantasyPros ownership %.
        Assert.Equal(
            ["player", "waiverRank", "expertNote", "playerPageUrl", "leagues", "ownershipHeadline"],
            entries[0].EnumerateObject().Select(p => p.Name)
        );
        Assert.False(entries[2].TryGetProperty("expertNote", out _));
    }

    [Fact]
    public async Task Each_configured_league_reports_its_League_availability()
    {
        await using var host = new Host(leagues: "L1,L2,L3");
        host.Stubs.SleeperApi.Transactions["L2:13"] = P4Dropped;
        host.Stubs.SleeperProvider.FailingLeagues.Add("L3");

        var entries = Rbs(await host.ReadAsync());

        var (p4, p1) = (entries[0], entries[2]);
        Assert.Equal("""{"state":"freeAgent"}""", Availability(p4, "L1"));
        Assert.Equal(
            """{"state":"onWaivers","waiverClearsAt":"2026-12-08T08:00:00+00:00"}""",
            Availability(p4, "L2")
        );
        Assert.Equal(
            """{"state":"unknown","reason":"unavailableLeague"}""",
            Availability(p4, "L3")
        );
        Assert.Equal("""{"state":"owned"}""", Availability(p1, "L1"));
        Assert.Equal("unowned", p4.GetProperty("ownershipHeadline").GetString());
        // Owned in every league that answered, but L3 is Unknown, so not "owned".
        Assert.Equal("ownedInSome", p1.GetProperty("ownershipHeadline").GetString());
        var league = p4.GetProperty("leagues")[0];
        Assert.Equal("sleeper", league.GetProperty("provider").GetString());
        Assert.Equal("Test League", league.GetProperty("leagueName").GetString());
    }

    [Fact]
    public async Task A_player_rostered_in_every_league_has_the_owned_headline()
    {
        await using var host = new Host(leagues: "L1,L2");

        var entries = Rbs(await host.ReadAsync());

        Assert.Equal("owned", entries[2].GetProperty("ownershipHeadline").GetString());
        // Ownership never moves a Waiver rank.
        Assert.Equal(["RB1", "RB2", "RB3"], Strings(entries, "waiverRank"));
    }

    [Fact]
    public async Task The_ranking_is_fetched_once_in_6_hours_and_again_after()
    {
        await using var host = new Host();
        await host.ReadAsync();

        host.Clock.Now = Saturday.AddHours(6).AddSeconds(-1);
        var cached = await host.ReadAsync();
        Assert.Equal(["DST", "RB"], Fetched(host));
        Assert.Equal(Saturday, cached.GetProperty("lastUpdatedUtc").GetDateTimeOffset());

        host.Clock.Now = Saturday.AddHours(6);
        var refreshed = await host.ReadAsync();
        Assert.Equal(["DST", "DST", "RB", "RB"], Fetched(host));
        Assert.Equal(host.Clock.Now, refreshed.GetProperty("lastUpdatedUtc").GetDateTimeOffset());
    }

    [Fact]
    public async Task Concurrent_first_reads_share_one_fetch()
    {
        await using var host = new Host();
        var answer = new TaskCompletionSource();
        host.Stubs.FantasyPros.Answer = answer.Task;

        var reads = Enumerable.Range(0, 8).Select(_ => host.ReadAsync()).ToArray();
        await Task.Delay(TimeSpan.FromMilliseconds(500)); // let every read miss the cache
        answer.SetResult();
        await Task.WhenAll(reads);

        Assert.Equal(["DST", "RB"], Fetched(host));
    }

    [Fact]
    public async Task A_cancelled_read_does_not_spend_a_second_fetch()
    {
        await using var host = new Host();
        var answer = new TaskCompletionSource();
        host.Stubs.FantasyPros.Answer = answer.Task;
        using var giveUp = new CancellationTokenSource();

        var abandoned = host.Client.GetAsync("/api/waiver-ranks", giveUp.Token);
        while (host.Stubs.FantasyPros.Requests.Count == 0)
            await Task.Delay(TimeSpan.FromMilliseconds(10));
        await giveUp.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => abandoned);
        answer.SetResult();
        await host.ReadAsync();

        Assert.Equal(["DST", "RB"], Fetched(host));
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, null, false)]
    [InlineData(null, "{}", false)]
    [InlineData(null, "null", false)]
    [InlineData(null, "not json", false)]
    [InlineData(null, null, true)]
    public async Task A_failed_fetch_is_a_502_and_is_not_retried_for_6_hours(
        HttpStatusCode? status,
        string? payload,
        bool timesOut
    )
    {
        await using var host = new Host();
        host.Stubs.FantasyPros.Status = status;
        host.Stubs.FantasyPros.TimesOut = timesOut;
        host.Stubs.FantasyPros.Json = payload ?? FantasyProsStub.Ranking();

        using var first = await host.GetAsync();
        host.Clock.Now = Saturday.AddHours(5);
        using var second = await host.GetAsync();

        Assert.Equal(HttpStatusCode.BadGateway, first.StatusCode);
        Assert.Equal(HttpStatusCode.BadGateway, second.StatusCode);
        Assert.Equal(["DST", "RB"], Fetched(host));

        host.Stubs.FantasyPros.Status = null;
        host.Stubs.FantasyPros.TimesOut = false;
        host.Stubs.FantasyPros.Json = FantasyProsStub.Ranking();
        host.Clock.Now = Saturday.AddHours(6);
        await host.ReadAsync();
        Assert.Equal(["DST", "DST", "RB", "RB"], Fetched(host));
    }

    [Fact]
    public async Task Without_an_api_key_there_is_no_call_and_the_app_still_runs()
    {
        await using var host = new Host(apiKey: "");

        using var ranks = await host.GetAsync();
        using var health = await host.Client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.BadGateway, ranks.StatusCode);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Empty(host.Stubs.FantasyPros.Requests);
    }

    [Fact]
    public async Task Outside_the_regular_season_there_is_no_call()
    {
        await using var host = new Host();
        host.Stubs.SleeperApi.State =
            """{ "season_type":"off", "week":1, "leg":1, "season":"2026", "league_season":"2026" }""";

        using var ranks = await host.GetAsync();

        Assert.Equal(HttpStatusCode.BadGateway, ranks.StatusCode);
        Assert.Empty(host.Stubs.FantasyPros.Requests);
    }
}
