using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace FantasyFootball.Api.Tests;

// The panel parameter: whose Waiver ranking is asked for, and the answer's panel field.
public sealed partial class WaiverRanksApiTests
{
    [Fact]
    public async Task A_request_without_a_panel_is_FantasyPros_and_the_answer_names_it()
    {
        await using var host = new Host();

        var body = await host.ReadAsync();

        Assert.Equal("ready", State(body));
        Assert.Equal("fantasyPros", body.GetProperty("panel").GetString());
    }

    [Theory]
    [InlineData("fantasyPros")]
    [InlineData("FANTASYPROS")]
    public async Task Asking_for_FantasyPros_is_the_same_answer_as_asking_for_no_panel(string panel)
    {
        await using var host = new Host();
        var byDefault = await host.ReadAsync();

        var explicitly = await host.ReadAsync($"?panel={panel}");

        Assert.Equal(byDefault.GetRawText(), explicitly.GetRawText());
        AssertCalls(host, refreshes: 1);
    }

    // "0" is not a name.
    [Theory]
    [InlineData("bogus")]
    [InlineData("")]
    [InlineData("0")]
    public async Task An_unknown_panel_is_a_client_error_and_calls_nothing(string panel)
    {
        await using var host = new Host();

        using var response = await host.GetAsync($"?panel={panel}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            $"Unknown Expert panel '{panel}'. Ask for fantasyPros or fantasyFootballers.",
            problem.GetProperty("detail").GetString()
        );
        Assert.Empty(host.Stubs.FantasyPros.Requests);
        Assert.Empty(host.Stubs.FantasyFootballers.Requests);
    }

    // A refresh is one attempt for a panel and week: the next week is a different one.
    [Fact]
    public async Task A_new_NFL_week_is_fetched_without_waiting_out_the_window()
    {
        await using var host = new Host();
        await host.ReadAsync();
        host.Clock.Now = Saturday.AddMinutes(6); // past Sleeper's cached state, inside the window
        host.Stubs.SleeperApi.State =
            """{ "season_type":"regular", "week":14, "leg":14, "season":"2026", "league_season":"2026" }""";
        host.Stubs.FantasyPros.Json = FantasyProsStub.Ranking().Replace("\"13\"", "\"14\"");
        host.Stubs.FantasyPros.Others["DST"] = FantasyProsStub
            .DstRanking()
            .Replace("\"13\"", "\"14\"");

        var next = await host.ReadAsync();

        AssertCalls(host, refreshes: 2);
        Assert.Equal(14, next.GetProperty("week").GetInt32());
    }
}
