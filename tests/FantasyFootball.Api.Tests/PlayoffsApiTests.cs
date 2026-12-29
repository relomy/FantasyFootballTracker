using System.Net;
using System.Text.Json;
using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Api.Tests;

public class PlayoffsApiTests
{
    private const string Route = "/api/leagues/sleeper/demo-league/playoffs";

    [Fact]
    public async Task GetPlayoffs_Sends_Statuses_And_Spot_Kinds_As_Camel_Case_Words()
    {
        using var factory = new ApiTestFactory();
        var game = new PlayoffGameDto(
            "r1g1",
            [17],
            PlayoffStatus.Upcoming,
            false,
            null,
            [
                PlayoffSpotDto.Team("7", "Test Team", 1, null),
                PlayoffSpotDto.Awaited(PlayoffOutcome.Winner, [2, 3]),
            ],
            null,
            []
        );
        factory.SleeperProvider.Playoffs = new PlayoffsDto(
            new PlayoffBracketDto([new PlayoffRoundDto([17], PlayoffStatus.Upcoming, [game])], [])
        );

        var body = await factory.CreateClient().GetStringAsync(Route);

        var round = JsonElement.Parse(body).GetProperty("bracket").GetProperty("rounds")[0];
        Assert.Equal("upcoming", round.GetProperty("status").GetString());
        var spots = round.GetProperty("games")[0].GetProperty("spots");
        Assert.Equal("team", spots[0].GetProperty("kind").GetString());
        Assert.Equal("awaited", spots[1].GetProperty("kind").GetString());
        Assert.Equal("winner", spots[1].GetProperty("outcome").GetString());
    }

    [Fact]
    public async Task GetPlayoffs_Answers_200_With_No_Bracket_Before_The_Playoffs()
    {
        using var factory = new ApiTestFactory();

        var body = await factory.CreateClient().GetStringAsync(Route);

        Assert.Equal(JsonValueKind.Null, JsonElement.Parse(body).GetProperty("bracket").ValueKind);
    }

    [Fact]
    public async Task GetPlayoffs_Returns_502_When_The_Provider_Read_Fails()
    {
        using var factory = new ApiTestFactory();
        factory.SleeperProvider.FailingLeagues.Add("demo-league");

        var res = await factory.CreateClient().GetAsync(Route);

        Assert.Equal(HttpStatusCode.BadGateway, res.StatusCode);
    }
}
