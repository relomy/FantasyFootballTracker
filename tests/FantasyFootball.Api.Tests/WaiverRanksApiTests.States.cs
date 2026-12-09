using System.Net;
using System.Text.Json;

namespace FantasyFootball.Api.Tests;

// Every state other than a fresh "ready". Each answers 200 and carries only what it knows.
public sealed partial class WaiverRanksApiTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Without_an_api_key_it_is_not_configured_and_the_app_still_runs(string? key)
    {
        await using var host = new Host(apiKey: key);

        var body = await host.ReadAsync();
        using var health = await host.Client.GetAsync("/api/health");

        Assert.Equal("""{"state":"notConfigured","panel":"fantasyPros"}""", body.GetRawText());
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Empty(host.Stubs.FantasyPros.Requests);
    }

    [Theory]
    [InlineData("off")]
    [InlineData("pre")]
    [InlineData("post")]
    public async Task Outside_the_regular_season_it_is_offseason_and_there_is_no_call(
        string seasonType
    )
    {
        await using var host = new Host();
        host.Stubs.SleeperApi.State =
            $$"""{ "season_type":"{{seasonType}}", "week":1, "leg":1, "season":"2026" }""";

        var body = await host.ReadAsync();

        Assert.Equal("""{"state":"offseason","panel":"fantasyPros"}""", body.GetRawText());
        Assert.Empty(host.Stubs.FantasyPros.Requests);
    }

    [Theory]
    [InlineData("not json", false)]
    [InlineData("""{ "season_type":"regular", "week":13 }""", false)] // names no season
    [InlineData(null, true)]
    public async Task A_failed_Sleeper_state_read_is_unavailable_not_offseason(
        string? state,
        bool timesOut
    )
    {
        await using var host = new Host();
        host.Stubs.SleeperApi.State = state ?? host.Stubs.SleeperApi.State;
        host.Stubs.SleeperApi.StateTimesOut = timesOut;

        var body = await host.ReadAsync();

        Assert.Equal("""{"state":"unavailable","panel":"fantasyPros"}""", body.GetRawText());
        Assert.Empty(host.Stubs.FantasyPros.Requests);
    }

    private const string NoPlayers = """{ "week":"13", "count": 0, "players": [] }""";

    private static string State(JsonElement body) => body.GetProperty("state").GetString()!;

    private static void AnswerEvery(Host host, string payload)
    {
        host.Stubs.FantasyPros.Json = payload;
        foreach (var position in OneRefresh)
            host.Stubs.FantasyPros.Others[position] = payload;
    }

    private static void Recover(Host host)
    {
        host.Stubs.FantasyPros.Status = null;
        host.Stubs.FantasyPros.TimesOut = false;
        host.Stubs.FantasyPros.Json = FantasyProsStub.Ranking();
        host.Stubs.FantasyPros.Others.Clear();
    }

    private static string RankingState(JsonElement body, string position) =>
        State(Ranking(body, position));

    private static bool IsStale(JsonElement answer) => answer.GetProperty("isStale").GetBoolean();

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, null, false)]
    [InlineData(null, "{}", false)]
    [InlineData(null, """{ "week":"13", "players":[] }""", false)] // no count
    [InlineData(null, """{ "count": 0, "players":[] }""", false)] // names no week
    [InlineData(null, "null", false)]
    [InlineData(null, "not json", false)]
    [InlineData(null, null, true)]
    public async Task A_failed_first_fetch_is_unavailable_and_is_not_retried_for_6_hours(
        HttpStatusCode? status,
        string? payload,
        bool timesOut
    )
    {
        await using var host = new Host();
        host.Stubs.FantasyPros.Status = status;
        host.Stubs.FantasyPros.TimesOut = timesOut;
        AnswerEvery(host, payload ?? FantasyProsStub.Ranking());

        var first = await host.ReadAsync();
        host.Clock.Now = Saturday.AddHours(5);
        var second = await host.ReadAsync();

        Assert.Equal("""{"state":"unavailable","panel":"fantasyPros"}""", first.GetRawText());
        Assert.Equal("""{"state":"unavailable","panel":"fantasyPros"}""", second.GetRawText());
        AssertCalls(host, refreshes: 1);

        Recover(host);
        host.Clock.Now = Saturday.AddHours(6);
        Assert.Equal("ready", State(await host.ReadAsync()));
        AssertCalls(host, refreshes: 2);
    }

    [Theory]
    [InlineData(null, NoPlayers)]
    [InlineData(HttpStatusCode.NotFound, "{}")]
    public async Task An_empty_or_missing_ranking_is_not_published(
        HttpStatusCode? status,
        string payload
    )
    {
        await using var host = new Host();
        host.Stubs.FantasyPros.Status = status;
        host.Stubs.FantasyPros.Json = payload;
        host.Stubs.FantasyPros.Others.Clear();

        var body = await host.ReadAsync();
        await host.ReadAsync();

        Assert.Equal(
            """{"state":"notPublished","panel":"fantasyPros","week":13}""",
            body.GetRawText()
        );
        AssertCalls(host, refreshes: 1);
    }

    private static string LastWeeks() =>
        FantasyProsStub.Ranking().Replace("\"week\": \"13\"", "\"week\": \"12\"");

    [Fact]
    public async Task Another_weeks_list_is_not_published_at_that_position()
    {
        await using var host = new Host();
        host.Stubs.FantasyPros.Json = LastWeeks();

        var body = await host.ReadAsync();

        Assert.Equal("""{"position":"RB","state":"notPublished"}""", Raw(body, "RB"));
        Assert.Equal("ready", RankingState(body, "DST"));
    }

    [Fact]
    public async Task Another_weeks_list_at_every_position_is_not_published()
    {
        await using var host = new Host();
        AnswerEvery(host, LastWeeks());

        var body = await host.ReadAsync();

        Assert.Equal(
            """{"state":"notPublished","panel":"fantasyPros","week":13}""",
            body.GetRawText()
        );
    }

    [Fact]
    public async Task A_failed_refresh_serves_the_last_good_copy_as_stale()
    {
        await using var host = new Host();
        await host.ReadAsync();
        host.Stubs.FantasyPros.Status = HttpStatusCode.TooManyRequests;

        // Two failed windows in a row keep the same copy, one attempt each.
        foreach (var hours in new[] { 6, 11, 12 })
        {
            host.Clock.Now = Saturday.AddHours(hours);
            var stale = await host.ReadAsync();
            Assert.Equal("ready", State(stale));
            Assert.True(stale.GetProperty("isStale").GetBoolean());
            Assert.Equal(Saturday, stale.GetProperty("lastUpdatedUtc").GetDateTimeOffset());
            Assert.Equal(["RB1", "RB2", "RB3"], Strings(Rbs(stale), "waiverRank"));
        }
        AssertCalls(host, refreshes: 3);

        Recover(host);
        host.Clock.Now = Saturday.AddHours(18);
        var fresh = await host.ReadAsync();
        Assert.False(fresh.GetProperty("isStale").GetBoolean());
        Assert.Equal(host.Clock.Now, fresh.GetProperty("lastUpdatedUtc").GetDateTimeOffset());
    }

    [Fact]
    public async Task A_new_week_never_falls_back_to_last_weeks_copy()
    {
        await using var host = new Host();
        await host.ReadAsync();
        host.Stubs.FantasyPros.Status = HttpStatusCode.InternalServerError;
        host.Stubs.SleeperApi.State =
            """{ "season_type":"regular", "week":14, "leg":14, "season":"2026" }""";
        // Past Sleeper's own cache of the state.
        host.Clock.Now = Saturday.AddHours(1);

        var body = await host.ReadAsync();

        Assert.Equal("""{"state":"unavailable","panel":"fantasyPros"}""", body.GetRawText());
        AssertCalls(host, refreshes: 2);
    }

    [Fact]
    public async Task A_failed_refresh_of_an_unpublished_ranking_is_unavailable()
    {
        await using var host = new Host();
        host.Stubs.FantasyPros.Json = NoPlayers;
        host.Stubs.FantasyPros.Others.Clear();
        await host.ReadAsync();
        host.Stubs.FantasyPros.Status = HttpStatusCode.InternalServerError;
        host.Clock.Now = Saturday.AddHours(6);

        var body = await host.ReadAsync();

        Assert.Equal("""{"state":"unavailable","panel":"fantasyPros"}""", body.GetRawText());
    }

    [Fact]
    public async Task One_position_with_no_copy_is_unavailable_and_the_others_still_show()
    {
        await using var host = new Host();
        host.Stubs.FantasyPros.Others["TE"] = "not json";

        var body = await host.ReadAsync();

        Assert.Equal("ready", State(body));
        Assert.Equal("""{"position":"TE","state":"unavailable"}""", Raw(body, "TE"));
        Assert.Equal("""{"position":"QB","state":"notPublished"}""", Raw(body, "QB"));
        Assert.Equal("ready", RankingState(body, "RB"));
        Assert.Equal(["RB1", "RB2", "RB3"], Strings(Rbs(body), "waiverRank"));
        Assert.False(IsStale(body));
        AssertCalls(host, refreshes: 1);
    }

    [Fact]
    public async Task A_mix_of_unavailable_and_unpublished_positions_is_ready()
    {
        await using var host = new Host();
        host.Stubs.FantasyPros.Json = "not json";
        host.Stubs.FantasyPros.Others.Clear();

        var body = await host.ReadAsync();

        Assert.Equal("ready", State(body));
        Assert.Equal("unavailable", RankingState(body, "RB"));
        Assert.Equal("notPublished", RankingState(body, "DST"));
        // No position has ranks, so there is no time to give.
        Assert.False(body.TryGetProperty("lastUpdatedUtc", out _));
    }

    [Fact]
    public async Task The_last_update_is_the_oldest_ranks_not_an_older_unpublished_read()
    {
        await using var host = new Host();
        // QB, which ranks nobody, is read first; every other position a minute later.
        host.Stubs.FantasyPros.Requested = position =>
            host.Clock.Now = position == "QB" ? Saturday : Saturday.AddMinutes(1);

        var body = await host.ReadAsync();

        Assert.Equal("notPublished", RankingState(body, "QB"));
        Assert.Equal(
            Saturday.AddMinutes(1),
            body.GetProperty("lastUpdatedUtc").GetDateTimeOffset()
        );
    }

    [Fact]
    public async Task One_positions_failed_refresh_keeps_its_copy_flagged_stale()
    {
        await using var host = new Host();
        await host.ReadAsync();
        host.Stubs.FantasyPros.Others["DST"] = "not json";
        host.Clock.Now = Saturday.AddHours(6);

        var body = await host.ReadAsync();

        Assert.True(IsStale(body));
        Assert.True(IsStale(Ranking(body, "DST")));
        Assert.False(IsStale(Ranking(body, "RB")));
        // The oldest copy served.
        Assert.Equal(Saturday, body.GetProperty("lastUpdatedUtc").GetDateTimeOffset());
        Assert.Equal(["DST1", "DST2", "DST3"], Strings(Entries(body, "DST"), "waiverRank"));
    }

    // Old news that nothing was out says nothing about now.
    [Fact]
    public async Task A_failed_refresh_of_one_unpublished_position_makes_it_unavailable()
    {
        await using var host = new Host();
        await host.ReadAsync();
        host.Stubs.FantasyPros.Others["QB"] = "not json";
        host.Clock.Now = Saturday.AddHours(6);

        var body = await host.ReadAsync();

        Assert.Equal("unavailable", RankingState(body, "QB"));
        Assert.Equal("notPublished", RankingState(body, "WR"));
        Assert.False(IsStale(body));
    }
}
