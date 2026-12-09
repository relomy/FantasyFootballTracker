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

        Assert.Equal("""{"state":"notConfigured"}""", body.GetRawText());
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

        Assert.Equal("""{"state":"offseason"}""", body.GetRawText());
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

        Assert.Equal("""{"state":"unavailable"}""", body.GetRawText());
        Assert.Empty(host.Stubs.FantasyPros.Requests);
    }

    private const string NoPlayers = """{ "week":"13", "count": 0, "players": [] }""";

    private static string State(JsonElement body) => body.GetProperty("state").GetString()!;

    private static void Recover(Host host)
    {
        host.Stubs.FantasyPros.Status = null;
        host.Stubs.FantasyPros.TimesOut = false;
        host.Stubs.FantasyPros.Json = FantasyProsStub.Ranking();
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, null, false)]
    [InlineData(null, "{}", false)]
    [InlineData(null, """{ "players":[] }""", false)] // no count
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
        host.Stubs.FantasyPros.Json = payload ?? FantasyProsStub.Ranking();

        var first = await host.ReadAsync();
        host.Clock.Now = Saturday.AddHours(5);
        var second = await host.ReadAsync();

        Assert.Equal("""{"state":"unavailable"}""", first.GetRawText());
        Assert.Equal("""{"state":"unavailable"}""", second.GetRawText());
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

        Assert.Equal("""{"state":"notPublished","week":13}""", body.GetRawText());
        AssertCalls(host, refreshes: 1);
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

        Assert.Equal("""{"state":"unavailable"}""", body.GetRawText());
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

        Assert.Equal("""{"state":"unavailable"}""", body.GetRawText());
    }

    [Fact]
    public async Task One_position_with_no_copy_makes_the_ranks_unavailable()
    {
        await using var host = new Host();
        host.Stubs.FantasyPros.Others["TE"] = "not json";

        var body = await host.ReadAsync();

        Assert.Equal("""{"state":"unavailable"}""", body.GetRawText());
        AssertCalls(host, refreshes: 1);
    }

    [Fact]
    public async Task One_positions_failed_refresh_marks_the_ranks_stale_from_its_copy()
    {
        await using var host = new Host();
        await host.ReadAsync();
        host.Stubs.FantasyPros.Others["DST"] = "not json";
        host.Clock.Now = Saturday.AddHours(6);

        var body = await host.ReadAsync();

        Assert.True(body.GetProperty("isStale").GetBoolean());
        // The oldest copy served.
        Assert.Equal(Saturday, body.GetProperty("lastUpdatedUtc").GetDateTimeOffset());
        Assert.Equal(["DST1", "DST2", "DST3"], Strings(Entries(body, "DST"), "waiverRank"));
    }
}
