using System.Net;

namespace FantasyFootball.Api.Tests;

// Per-panel states, attempts and caching: each Expert panel's week is its own attempt, and a state
// of one panel never reaches the other.
public sealed partial class WaiverRanksApiTests
{
    [Theory]
    [InlineData("", "fantasyPros")]
    [InlineData(Ffbs, "fantasyFootballers")]
    public async Task The_offseason_makes_no_call_to_either_panel(string query, string panel)
    {
        await using var host = new Host();
        host.Stubs.SleeperApi.State =
            """{ "season_type":"off", "week":1, "leg":1, "season":"2026" }""";

        var body = await host.ReadAsync(query);

        Assert.Equal($$"""{"state":"offseason","panel":"{{panel}}"}""", body.GetRawText());
        Assert.Empty(host.Stubs.FantasyPros.Requests);
        Assert.Empty(host.Stubs.FantasyFootballers.Requests);
    }

    [Fact]
    public async Task A_failed_FFBs_read_is_not_retried_for_6_hours_and_a_recovery_is_then_read()
    {
        await using var host = new Host(apiKey: null);
        host.Stubs.FantasyFootballers.Status = HttpStatusCode.ServiceUnavailable;

        var first = await host.ReadAsync(Ffbs);
        host.Clock.Now = Saturday.AddHours(5);
        var second = await host.ReadAsync(Ffbs);

        Assert.Equal("unavailable", State(first));
        Assert.Equal("unavailable", State(second));
        Assert.Single(host.Stubs.FantasyFootballers.Requests);

        host.Stubs.FantasyFootballers.Status = null;
        host.Clock.Now = Saturday.AddHours(6);
        Assert.Equal("ready", State(await host.ReadAsync(Ffbs)));
        Assert.Equal(2, host.Stubs.FantasyFootballers.Requests.Count);
    }

    [Fact]
    public async Task Each_panel_keeps_its_own_6_hour_window()
    {
        await using var host = new Host();
        await host.ReadAsync(); // FPros at 0h
        host.Clock.Now = Saturday.AddHours(5);
        await host.ReadAsync(Ffbs); // FFBs' first read is not served from FPros' window
        host.Clock.Now = Saturday.AddHours(6);
        await host.ReadAsync(); // FPros is due again, FFBs is not
        await host.ReadAsync(Ffbs);

        AssertCalls(host, refreshes: 2);
        Assert.Single(host.Stubs.FantasyFootballers.Requests);

        host.Clock.Now = Saturday.AddHours(11);
        await host.ReadAsync(Ffbs);

        Assert.Equal(2, host.Stubs.FantasyFootballers.Requests.Count);
        AssertCalls(host, refreshes: 2);
    }

    [Fact]
    public async Task An_FFBs_outage_leaves_a_stale_FPros_copy_and_the_FFBs_one_alone()
    {
        await using var host = new Host();
        await host.ReadAsync();
        await host.ReadAsync(Ffbs);
        host.Clock.Now = Saturday.AddHours(6);
        host.Stubs.FantasyFootballers.Status = HttpStatusCode.ServiceUnavailable;

        var fpros = await host.ReadAsync();
        var ffbs = await host.ReadAsync(Ffbs);

        Assert.False(fpros.GetProperty("isStale").GetBoolean());
        Assert.True(ffbs.GetProperty("isStale").GetBoolean());
        Assert.Equal("fantasyPros", fpros.GetProperty("panel").GetString());
        Assert.Equal("fantasyFootballers", ffbs.GetProperty("panel").GetString());
    }

    [Fact]
    public async Task A_new_NFL_week_re_reads_the_FFBs_page_without_waiting_out_the_window()
    {
        await using var host = new Host(apiKey: null);
        await host.ReadAsync(Ffbs);
        host.Clock.Now = Saturday.AddMinutes(6); // past Sleeper's cached state, inside the window
        host.Stubs.SleeperApi.State =
            """{ "season_type":"regular", "week":14, "leg":14, "season":"2026", "league_season":"2026" }""";
        host.Stubs.FantasyFootballers.Html = FantasyFootballersStub.Page(week: 14);

        var next = await host.ReadAsync(Ffbs);

        Assert.Equal(2, host.Stubs.FantasyFootballers.Requests.Count);
        Assert.Equal(14, next.GetProperty("week").GetInt32());
    }
}
