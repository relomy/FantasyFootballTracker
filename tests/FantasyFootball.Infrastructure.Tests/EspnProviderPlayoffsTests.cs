using System.Globalization;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Tests.Http;

namespace FantasyFootball.Infrastructure.Tests;

// GetPlayoffsAsync: one ESPN league read turned into a bracket.
public sealed partial class EspnProviderTests
{
    private const string PlayoffsPath = "apis/v3/games/ffl/seasons/2025/segments/0/leagues/12345";

    private static HttpClient EspnHttp(StubHttpMessageHandler handler) =>
        new(handler, disposeHandler: false) { BaseAddress = new Uri("https://espn.test/") };

    private static async Task<PlayoffsDto> Read(StubHttpMessageHandler handler)
    {
        using var http = EspnHttp(handler);
        var provider = CreateProvider(playoffs: new EspnPlayoffReader(new FakeFactory(http)));
        return await provider.GetPlayoffsAsync("12345");
    }

    private static async Task<PlayoffBracketDto?> Playoffs(EspnPlayoffFixture fixture) =>
        (await Payload(fixture.Json())).Bracket;

    private static async Task<PlayoffsDto> Payload(string json)
    {
        using var handler = new StubHttpMessageHandler();
        handler.AddJson(PlayoffsPath, json);
        return await Read(handler);
    }

    // "5:55" (seed and score), "Winner of r2g1", "TBD".
    private static string Text(PlayoffSpotDto s) =>
        s.Kind switch
        {
            PlayoffSpotKind.Team => string.Create(
                CultureInfo.InvariantCulture,
                $"{s.Seed}:{s.Score}"
            ),
            PlayoffSpotKind.Awaited => $"{s.Outcome} of {s.GameId}",
            _ => "TBD",
        };

    private static string Text(PlayoffGameDto g) => string.Join(" / ", g.Spots.Select(Text));

    [Fact]
    public async Task GetPlayoffs_Has_No_Bracket_During_The_Regular_Season()
    {
        Assert.Null(await Playoffs(new EspnPlayoffFixture { CurrentWeek = 14 }));
    }

    [Fact]
    public async Task GetPlayoffs_Reads_The_Four_Views_In_One_Request()
    {
        using var handler = new StubHttpMessageHandler();
        handler.AddJson(PlayoffsPath, EspnPlayoffFixture.SemifinalsLive().Json());

        await Read(handler);

        Assert.Equal(
            PlayoffsPath + "?view=mMatchupScore&view=mSettings&view=mTeam&view=mStandings",
            Assert.Single(handler.RequestedPaths)
        );
    }

    [Fact]
    public async Task GetPlayoffs_Shows_Three_Rounds_With_Seeds_Names_And_Scores()
    {
        var bracket = (await Playoffs(EspnPlayoffFixture.SemifinalsLive()))!;

        Assert.Equal(
            ["r2g1", "r2g2", "p1"],
            bracket
                .Rounds.SelectMany(r => r.Games)
                .Concat(bracket.PlacementGames)
                .Where(g => g.ThisWeek)
                .Select(g => g.Id)
        );
        Assert.Equal([15, 16, 17], bracket.Rounds.SelectMany(r => r.Weeks));
        Assert.Equal(
            [PlayoffStatus.Final, PlayoffStatus.Live, PlayoffStatus.Upcoming],
            bracket.Rounds.Select(r => r.Status)
        );
        Assert.Equal(
            ["1:", "4:90.5 / 5:101.25", "3:80 / 6:120", "2:"],
            bracket.Rounds[0].Games.Select(Text)
        );
        Assert.Equal(["1:40.5 / 5:55", "6:33 / 2:61"], bracket.Rounds[1].Games.Select(Text));
        Assert.Equal(["Winner of r2g1 / Winner of r2g2"], bracket.Rounds[2].Games.Select(Text));
        var top = bracket.Rounds[1].Games[0].Spots[0];
        Assert.Equal(("1", "Team 1"), (top.TeamId, top.Name));
    }

    [Fact]
    public async Task GetPlayoffs_Links_Each_Game_To_The_Games_That_Fill_It()
    {
        var rounds = (await Playoffs(EspnPlayoffFixture.SemifinalsLive()))!.Rounds;

        var first = rounds[0].Games.Select(g => g.Id).ToList();
        Assert.Empty(rounds[0].Games[0].From);
        Assert.Equal(first.Take(2), rounds[1].Games[0].From);
        Assert.Equal(first.Skip(2), rounds[1].Games[1].From);
        Assert.Equal(rounds[1].Games.Select(g => g.Id), rounds[2].Games[0].From);
    }

    [Fact]
    public async Task GetPlayoffs_Never_Reads_A_Bye_As_In_Progress()
    {
        var fixture = new EspnPlayoffFixture { CurrentWeek = 15 }
            .Bye(15, 1)
            .Live(15, 4, 5, 1, 2)
            .Live(15, 3, 6, 1, 2)
            .Bye(15, 2);
        var json = fixture
            .Json()
            .Replace(
                "\"teamId\":1,",
                "\"teamId\":1,\"totalPointsLive\":88,",
                StringComparison.Ordinal
            );

        var bye = (await Payload(json)).Bracket!.Rounds[0].Games[0];

        Assert.Equal((PlayoffStatus.Upcoming, false), (bye.Status, bye.ThisWeek));
    }

    [Fact]
    public async Task GetPlayoffs_Names_A_Winner_Only_When_Espn_Does()
    {
        var rounds = (await Playoffs(EspnPlayoffFixture.SemifinalsLive()))!.Rounds;

        Assert.Equal([null, "5", "6", null], rounds[0].Games.Select(g => g.WinnerTeamId));
        // Team 5 leads and team 2 leads; neither has won.
        Assert.Equal([null, null], rounds[1].Games.Select(g => g.WinnerTeamId));
    }

    [Fact]
    public async Task GetPlayoffs_Shows_A_Tied_Game_In_The_Current_Week_With_No_Winner()
    {
        var bracket = await Playoffs(
            new EspnPlayoffFixture()
                .Bye(15, 1)
                .Played(15, 4, 5, 90.5m, 101.25m, "AWAY")
                .Played(15, 3, 6, 80, 120, "AWAY")
                .Bye(15, 2)
                .Played(15, 7, 8, 70, 60, "HOME", EspnPlayoffFixture.Missed)
                .Played(16, 1, 5, 0, 0, "TIE")
                .Live(16, 2, 6, 61, 33)
                .Live(16, 3, 4, 20, 10, EspnPlayoffFixture.Placement)
                .Live(16, 7, 8, 1, 2, EspnPlayoffFixture.Missed)
        );

        var game = bracket!.Rounds[1].Games[0];
        Assert.Equal("1:0 / 5:0", Text(game));
        Assert.Null(game.WinnerTeamId);
    }

    [Fact]
    public async Task GetPlayoffs_Lists_The_Placement_Game_And_The_Third_Place_Game_To_Come()
    {
        var games = (await Playoffs(EspnPlayoffFixture.SemifinalsLive()))!.PlacementGames;

        Assert.Equal(["3:20 / 4:10", "Loser of r2g1 / Loser of r2g2"], games.Select(Text));
        Assert.Equal([null, 3], games.Select(g => g.Place));
        Assert.Equal([16, 17], games.SelectMany(g => g.Weeks));
        Assert.Equal([PlayoffStatus.Live, PlayoffStatus.Upcoming], games.Select(g => g.Status));
    }

    private static EspnPlayoffFixture SemifinalsDone() =>
        new EspnPlayoffFixture { CurrentWeek = 17 }
            .Bye(15, 1)
            .Played(15, 4, 5, 90, 101, "AWAY")
            .Played(15, 3, 6, 80, 120, "AWAY")
            .Bye(15, 2)
            .Played(16, 1, 5, 99, 130, "AWAY")
            .Played(16, 2, 6, 140, 77, "HOME")
            .Played(16, 3, 4, 95, 85, "HOME", EspnPlayoffFixture.Placement);

    [Fact]
    public async Task GetPlayoffs_Shows_The_Decided_Final_With_Its_Placement_Games()
    {
        var bracket = (
            await Playoffs(
                SemifinalsDone()
                    .Played(17, 5, 2, 88.5m, 120, "AWAY")
                    .Played(17, 1, 6, 111, 90, "HOME", EspnPlayoffFixture.Placement)
                    .Played(17, 3, 4, 100, 70, "HOME", EspnPlayoffFixture.Placement)
            )
        )!;

        Assert.All(bracket.Rounds, r => Assert.Equal(PlayoffStatus.Final, r.Status));
        var final = Assert.Single(bracket.Rounds[2].Games);
        Assert.Equal("5:88.5 / 2:120", Text(final));
        Assert.Equal("2", final.WinnerTeamId);
        Assert.Equal(
            [(16, null), (17, 3), (17, 5)],
            bracket.PlacementGames.Select(g => (g.Weeks[0], g.Place))
        );
    }

    [Fact]
    public async Task GetPlayoffs_Leaves_A_Cross_Placement_Game_Unnumbered()
    {
        var bracket = (
            await Playoffs(
                SemifinalsDone().Listed(17, 5, 2).Listed(17, 1, 3, EspnPlayoffFixture.Placement)
            )
        )!;

        Assert.Null(bracket.PlacementGames[^1].Place);
    }

    [Fact]
    public async Task GetPlayoffs_Fills_The_Final_From_Named_Winners_Before_Espn_Lists_It()
    {
        var bracket = (await Playoffs(SemifinalsDone()))!;

        Assert.Equal("5: / 2:", Text(bracket.Rounds[2].Games[0]));
        Assert.Equal("1: / 6:", Text(bracket.PlacementGames[^1]));
        Assert.Equal(PlayoffStatus.Upcoming, bracket.Rounds[2].Status);
    }

    [Fact]
    public async Task GetPlayoffs_Makes_No_Third_Place_Game_When_Consolation_Is_Off()
    {
        var fixture = new EspnPlayoffFixture
        {
            PlayoffTeams = 4,
            CurrentWeek = 15,
            NoConsolation = true,
        }
            .Live(15, 1, 4, 1, 2)
            .Live(15, 2, 3, 1, 2);

        Assert.Empty((await Playoffs(fixture))!.PlacementGames);
    }

    [Fact]
    public async Task GetPlayoffs_Names_No_Team_For_A_Spot_Two_Rounds_Away()
    {
        var fixture = new EspnPlayoffFixture { CurrentWeek = 15 }
            .Bye(15, 1)
            .Live(15, 4, 5, 1, 2)
            .Live(15, 3, 6, 1, 2)
            .Bye(15, 2);

        var rounds = (await Playoffs(fixture))!.Rounds;

        Assert.Equal(["1: / Winner of r1g2", "Winner of r1g3 / 2:"], rounds[1].Games.Select(Text));
        // The semifinals have one known team each, so the web reads these as To be decided.
        Assert.Equal("Winner of r2g1 / Winner of r2g2", Text(rounds[2].Games[0]));
    }

    [Fact]
    public async Task GetPlayoffs_With_Reseeding_Leaves_Unsettled_Opponents_To_Be_Decided()
    {
        var fixture = new EspnPlayoffFixture { CurrentWeek = 15, Reseed = true }
            .Bye(15, 1)
            .Live(15, 4, 5, 1, 2)
            .Live(15, 3, 6, 1, 2)
            .Bye(15, 2);

        var rounds = (await Playoffs(fixture))!.Rounds;

        Assert.Equal(["1: / TBD", "2: / TBD"], rounds[1].Games.Select(Text));
        Assert.All(rounds[1].Games, g => Assert.Empty(g.From));
    }

    [Fact]
    public async Task GetPlayoffs_With_Reseeding_Pairs_Best_With_Worst_Once_All_Are_Known()
    {
        var fixture = new EspnPlayoffFixture { CurrentWeek = 16, Reseed = true }
            .Bye(15, 1)
            .Played(15, 4, 5, 90, 80, "HOME")
            .Played(15, 3, 6, 80, 120, "AWAY")
            .Bye(15, 2);

        var rounds = (await Playoffs(fixture))!.Rounds;

        Assert.Equal(["1: / 6:", "2: / 4:"], rounds[1].Games.Select(Text));
    }

    [Fact]
    public async Task GetPlayoffs_With_Reseeding_Draws_Listed_Games_Beside_Their_Feeders()
    {
        var fixture = new EspnPlayoffFixture { CurrentWeek = 16, Reseed = true }
            .Bye(15, 1)
            .Played(15, 4, 5, 90, 80, "HOME")
            .Played(15, 3, 6, 80, 120, "AWAY")
            .Bye(15, 2)
            .Live(16, 1, 6, 1, 2)
            .Live(16, 2, 4, 1, 2);

        var rounds = (await Playoffs(fixture))!.Rounds;

        Assert.Equal(["1:", "3:80 / 6:120", "4:90 / 5:80", "2:"], rounds[0].Games.Select(Text));
        Assert.Equal(rounds[0].Games.Take(2).Select(g => g.Id), rounds[1].Games[0].From);
    }

    [Fact]
    public async Task GetPlayoffs_Shows_A_Two_Week_Round_With_Both_Weeks()
    {
        var fixture = new EspnPlayoffFixture
        {
            PlayoffTeams = 2,
            CurrentWeek = 15,
            WeeksPerRound = 2,
        }.Live(15, 1, 2, 3, 4);

        var round = Assert.Single((await Playoffs(fixture))!.Rounds);

        Assert.Equal([15, 16], round.Weeks);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"status":{"currentMatchupPeriod":16},"schedule":[]}""")]
    public async Task GetPlayoffs_Throws_ProviderUnavailable_On_A_Payload_Without_Its_Parts(
        string json
    )
    {
        await Assert.ThrowsAsync<ProviderUnavailableException>(() => Payload(json));
    }

    [Fact]
    public async Task GetPlayoffs_Throws_ProviderUnavailable_When_No_Bracket_Game_Is_Listed()
    {
        await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            Playoffs(new EspnPlayoffFixture())
        );
    }

    [Fact]
    public async Task GetPlayoffs_Leaves_The_Callers_Cancellation_As_Cancellation()
    {
        using var handler = new StubHttpMessageHandler
        {
            ResponseGate = new TaskCompletionSource().Task,
        };
        using var http = EspnHttp(handler);
        var provider = CreateProvider(playoffs: new EspnPlayoffReader(new FakeFactory(http)));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            provider.GetPlayoffsAsync("12345", new CancellationToken(canceled: true))
        );
    }

    [Fact]
    public async Task GetPlayoffs_Reads_A_Timeout_As_A_Failure()
    {
        using var handler = new StubHttpMessageHandler();
        handler.AddResponder(PlayoffsPath, _ => throw new TaskCanceledException());

        await Assert.ThrowsAsync<ProviderUnavailableException>(() => Read(handler));
    }

    [Fact]
    public async Task GetPlayoffs_Throws_ProviderUnavailable_When_Espn_Fails()
    {
        using var handler = new StubHttpMessageHandler();

        await Assert.ThrowsAsync<ProviderUnavailableException>(() => Read(handler));
    }
}
