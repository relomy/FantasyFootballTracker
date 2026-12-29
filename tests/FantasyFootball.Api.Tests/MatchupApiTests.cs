using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Api.Tests;

public class MatchupApiTests
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    [Fact]
    public async Task GetMatchup_Returns_The_Providers_Pairing_For_The_Requested_Team()
    {
        using var factory = new ApiTestFactory();
        factory.SleeperProvider.Matchup = MatchupDto.Paired(
            9,
            new TeamDto("r2", "Bravo", "Bob"),
            [new PlayerDto("p1", "Player One", "RB", "SF") { Slot = RosterSlot.Starter }]
        );

        var res = await factory
            .CreateClient()
            .GetAsync("/api/leagues/sleeper/demo-league/matchup?teamId=r1");

        res.EnsureSuccessStatusCode();
        var matchup = await res.Content.ReadFromJsonAsync<MatchupDto>(Wire);
        Assert.Equal(9, matchup!.Week);
        Assert.Equal("Bravo", matchup.Opponent!.Name);
        Assert.Equal("p1", Assert.Single(matchup.Starters).PlayerId);
        Assert.Equal("r1", factory.SleeperProvider.LastMatchupTeamRequested);
    }

    [Fact]
    public async Task GetMatchup_Sends_The_Providers_Scores_With_An_Unknown_One_As_Null()
    {
        using var factory = new ApiTestFactory();
        factory.SleeperProvider.Matchup = MatchupDto.Paired(
            9,
            new TeamDto("r2", "Bravo", "Bob"),
            [new PlayerDto("p1", "Player One", "RB", "SF") { Slot = RosterSlot.Starter }],
            new MatchupScores(88.4m, null)
        );

        var body = await factory
            .CreateClient()
            .GetFromJsonAsync<JsonElement>("/api/leagues/sleeper/demo-league/matchup?teamId=r1");

        // The defense-rank step maps the starters on the way out and must keep the scores.
        var scores = body.GetProperty("scores");
        Assert.Equal(88.4m, scores.GetProperty("yours").GetDecimal());
        Assert.Equal(JsonValueKind.Null, scores.GetProperty("theirs").ValueKind);
    }

    [Fact]
    public async Task GetMatchup_Answers_200_With_No_Opponent_When_There_Is_No_Pairing()
    {
        using var factory = new ApiTestFactory();

        var res = await factory
            .CreateClient()
            .GetAsync("/api/leagues/sleeper/demo-league/matchup?teamId=r1");

        res.EnsureSuccessStatusCode();
        var matchup = await res.Content.ReadFromJsonAsync<MatchupDto>(Wire);
        Assert.Null(matchup!.Opponent);
        Assert.Empty(matchup.Starters);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?teamId=")]
    [InlineData("?teamId=%20")]
    public async Task GetMatchup_Rejects_A_Missing_TeamId(string query)
    {
        using var factory = new ApiTestFactory();

        var res = await factory
            .CreateClient()
            .GetAsync($"/api/leagues/sleeper/demo-league/matchup{query}");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task GetMatchup_Returns_502_When_The_Provider_Read_Fails()
    {
        using var factory = new ApiTestFactory();
        factory.SleeperProvider.FailingLeagues.Add("demo-league");

        var res = await factory
            .CreateClient()
            .GetAsync("/api/leagues/sleeper/demo-league/matchup?teamId=r1");

        Assert.Equal(HttpStatusCode.BadGateway, res.StatusCode);
    }
}
