using System.Globalization;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests;

// GetPlayoffsAsync: an invented 8-team league with 6 playoff teams from week 15, in the shape of
// Sleeper's payloads. Roster n's record puts it at seed n, so rosters 1 and 2 sit round 1 out.
public partial class SleeperProviderTests
{
    private const string Bracket = "v1/league/demo-league/winners_bracket";

    private const string SixTeamBracket = """
        [
          { "m":1, "r":1, "t1":4, "t2":5, "w":5, "l":4 },
          { "m":2, "r":1, "t1":3, "t2":6, "w":3, "l":6 },
          { "m":3, "r":2, "t1":1, "t2":5, "t2_from":{"w":1}, "w":null, "l":null },
          { "m":4, "r":2, "t1":2, "t2":3, "t2_from":{"w":2}, "w":null, "l":null },
          { "m":5, "r":2, "p":5, "t1":4, "t2":6, "t1_from":{"l":1}, "t2_from":{"l":2} },
          { "m":6, "r":3, "p":1, "t1":null, "t2":null, "t1_from":{"w":3}, "t2_from":{"w":4} },
          { "m":7, "r":3, "p":3, "t1":null, "t2":null, "t1_from":{"l":3}, "t2_from":{"l":4} }
        ]
        """;

    private static string PlayoffLeague(
        string settings =
            """{ "playoff_week_start":15, "playoff_teams":6, "playoff_round_type":0 }""",
        int season = 2026
    ) =>
        $$"""{ "league_id":"demo-league", "name":"Demo", "season":{{season}}, "sport":"nfl", "settings":{{settings}} }""";

    private static string NflState(int week, string type = "regular") =>
        $$"""{ "season_type":"{{type}}", "season":"2026", "week":{{week}} }""";

    // Roster n scores 100 + n, unless the week's override says otherwise.
    private static string Week(params (int Roster, string Points)[] overrides) =>
        Json(
            Enumerable
                .Range(1, 8)
                .Select(n =>
                {
                    var points = overrides.FirstOrDefault(o => o.Roster == n).Points;
                    return $$"""{ "roster_id":{{n}}, "matchup_id":1, "points":{{points ?? $"{100 + n}"}} }""";
                })
        );

    private static string Records(Func<int, string>? settings = null) =>
        Json(
            Enumerable
                .Range(1, 8)
                .Select(n =>
                {
                    var record = settings?.Invoke(n)
                        ?? $$"""{ "wins":{{(20 - n) / 2}}, "fpts":{{2000 - n}}, "fpts_decimal":5 }""";
                    return $$"""{ "roster_id":{{n}}, "owner_id":"u{{n}}", "settings":{{record}} }""";
                })
        );

    private static Dictionary<string, string> PlayoffRoutes(
        int week = 16,
        string bracket = SixTeamBracket
    ) =>
        new()
        {
            ["v1/state/nfl"] = NflState(week),
            ["v1/league/demo-league"] = PlayoffLeague(),
            [Bracket] = bracket,
            ["v1/league/demo-league/users"] = """
                [ { "user_id":"u1", "display_name":"Owner 1", "metadata":{ "team_name":"Team 1" } } ]
                """,
            ["v1/league/demo-league/rosters"] = Records(),
            ["v1/league/demo-league/matchups/15"] = Week(),
            ["v1/league/demo-league/matchups/16"] = Week((3, "0"), (6, "0"), (4, "0")),
            ["v1/league/demo-league/matchups/17"] = Week(),
        };

    private static async Task<PlayoffBracketDto?> PlayoffsAsync(Dictionary<string, string> routes)
    {
        var (sut, _, http) = BuildProviderWithStub(routes);
        using var ownedHttp = http;
        return (await sut.GetPlayoffsAsync("demo-league")).Bracket;
    }

    // "seed:team:score" for a team, "outcome:game" for a spot still awaited.
    private static string[] Spots(PlayoffGameDto game) =>
        game
            .Spots.Select(s =>
                s.Kind == PlayoffSpotKind.Team
                    ? string.Create(CultureInfo.InvariantCulture, $"{s.Seed}:{s.TeamId}:{s.Score}")
                    : $"{s.Outcome}:{s.GameId}"
            )
            .ToArray();

    [Fact]
    public async Task GetPlayoffsAsync_Lays_Out_The_Rounds_With_The_Byes_Sleeper_Leaves_Out()
    {
        var bracket = await PlayoffsAsync(PlayoffRoutes());

        Assert.NotNull(bracket);
        Assert.Equal([15, 16, 17], bracket.Rounds.Select(r => Assert.Single(r.Weeks)));
        Assert.Equal(
            [PlayoffStatus.Final, PlayoffStatus.Live, PlayoffStatus.Upcoming],
            bracket.Rounds.Select(r => r.Status)
        );
        var first = bracket.Rounds[0].Games;
        Assert.Equal(["r1g1", "r1g2", "r1g3", "r1g4"], first.Select(g => g.Id));
        Assert.Equal(["1:r1:"], Spots(first[0]));
        Assert.Equal(["4:r4:104", "5:r5:105"], Spots(first[1]));
        Assert.Equal("r5", first[1].WinnerTeamId);
        Assert.Equal(["2:r2:"], Spots(first[2]));
        Assert.Equal(["3:r3:103", "6:r6:106"], Spots(first[3]));
        var semifinal = bracket.Rounds[1].Games[0];
        Assert.Equal(["1:r1:101", "5:r5:105"], Spots(semifinal));
        Assert.Equal(["r1g1", "r1g2"], semifinal.From);
        Assert.True(semifinal.ThisWeek);
        Assert.Equal(["Winner:r2g1", "Winner:r2g2"], Spots(bracket.Rounds[2].Games[0]));
        Assert.Equal(new TeamDto("r1", "Team 1", "Owner 1").Name, first[0].Spots[0].Name);
        Assert.Equal("Team 4", first[1].Spots[0].Name);
    }

    [Fact]
    public async Task GetPlayoffsAsync_Lists_Every_Other_Game_Of_The_Bracket_As_A_Placement_Game()
    {
        var bracket = await PlayoffsAsync(PlayoffRoutes());

        var games = bracket!.PlacementGames;
        Assert.Equal([5, 3], games.Select(g => g.Place));
        Assert.Equal(["p1", "p2"], games.Select(g => g.Id));
        Assert.Equal(["Loser:r2g1", "Loser:r2g2"], Spots(games[1]));
    }

    [Fact]
    public async Task GetPlayoffsAsync_Names_No_Winner_That_Sleeper_Does_Not()
    {
        var bracket = await PlayoffsAsync(PlayoffRoutes(week: 17));

        var semifinal = bracket!.Rounds[1].Games[0];
        Assert.Equal(PlayoffStatus.Final, semifinal.Status);
        Assert.Null(semifinal.WinnerTeamId);
    }

    [Theory]
    [InlineData(16, null)] // the week is still being played: a zero is no score
    [InlineData(17, "0")] // the week is over: a zero is the score
    public async Task GetPlayoffsAsync_Counts_A_Zero_Only_Once_The_Week_Is_Over(
        int week,
        string? score
    )
    {
        var bracket = await PlayoffsAsync(PlayoffRoutes(week));

        Assert.Equal($"3:r3:{score}", Spots(bracket!.Rounds[1].Games[1])[1]);
    }

    [Fact]
    public async Task GetPlayoffsAsync_Takes_The_Commissioners_Correction_Over_The_Points()
    {
        var routes = PlayoffRoutes();
        routes["v1/league/demo-league/matchups/16"] = """
            [ { "roster_id":1, "points":90.5, "custom_points":120.25 },
              { "roster_id":2, "points":1 }, { "roster_id":3, "points":1 },
              { "roster_id":4, "points":1 }, { "roster_id":5, "points":1 },
              { "roster_id":6, "points":1 } ]
            """;

        var bracket = await PlayoffsAsync(routes);

        Assert.Equal("1:r1:120.25", Spots(bracket!.Rounds[1].Games[0])[0]);
    }

    [Fact]
    public async Task GetPlayoffsAsync_Reads_A_Feeding_Link_Given_In_Place_Of_A_Team()
    {
        var routes = PlayoffRoutes(
            bracket: SixTeamBracket.Replace(
                """
                "t1":null, "t2":null, "t1_from":{"w":3}, "t2_from":{"w":4}
                """.Trim(),
                """
                "t1":{"w":3}, "t2":{"w":4}
                """.Trim(),
                StringComparison.Ordinal
            )
        );

        var bracket = await PlayoffsAsync(routes);

        Assert.Equal(["Winner:r2g1", "Winner:r2g2"], Spots(bracket!.Rounds[2].Games[0]));
    }

    [Fact]
    public async Task GetPlayoffsAsync_Treats_An_Unplaced_Consolation_Game_As_A_Placement_Game()
    {
        var routes = PlayoffRoutes(
            week: 15,
            bracket: """
            [
              { "m":1, "r":1, "t1":1, "t2":4 },
              { "m":2, "r":1, "t1":2, "t2":3 },
              { "m":3, "r":2, "p":1, "t1_from":{"w":1}, "t2_from":{"w":2} },
              { "m":4, "r":2, "t1_from":{"l":1}, "t2_from":{"l":2} }
            ]
            """
        );
        routes["v1/league/demo-league"] = PlayoffLeague(
            """{ "playoff_week_start":15, "playoff_teams":4, "playoff_round_type":0 }"""
        );

        var bracket = await PlayoffsAsync(routes);

        Assert.Equal(2, bracket!.Rounds.Count);
        Assert.Null(Assert.Single(bracket.PlacementGames).Place);
        Assert.Equal([1, 4], bracket.Rounds[0].Games[0].Spots.Select(s => s.Seed));
    }

    [Theory]
    [InlineData(1, 8)] // the best records are not the bracket's teams
    [InlineData(3, 1)] // a team with a bye does not hold a top seed
    [InlineData(4, 3)] // a first-round game is not best against worst
    public async Task GetPlayoffsAsync_Shows_No_Seed_When_The_Records_Disagree_With_The_Bracket(
        int first,
        int second
    )
    {
        var routes = PlayoffRoutes();
        routes["v1/league/demo-league/rosters"] = Records(n =>
        {
            var seed = Swapped(n, first, second);
            return $$"""{ "wins":{{20 - seed}}, "fpts":1000 }""";
        });

        var bracket = await PlayoffsAsync(routes);

        Assert.All(bracket!.Rounds.SelectMany(r => r.Games).SelectMany(g => g.Spots), s =>
            Assert.Null(s.Seed)
        );
    }

    private static int Swapped(int n, int first, int second)
    {
        if (n == first)
            return second;
        return n == second ? first : n;
    }

    [Fact]
    public async Task GetPlayoffsAsync_Shows_No_Seed_When_A_Record_Is_Missing()
    {
        var routes = PlayoffRoutes();
        routes["v1/league/demo-league/rosters"] = Records(n =>
            n == 8 ? "{}" : $$"""{ "wins":{{20 - n}}, "fpts":1000 }"""
        );

        var bracket = await PlayoffsAsync(routes);

        Assert.Null(bracket!.Rounds[0].Games[0].Spots[0].Seed);
    }

    [Theory]
    [InlineData("""{ "playoff_week_start":15, "playoff_teams":6, "playoff_round_type":1 }""")]
    [InlineData("""{ "playoff_week_start":15, "playoff_teams":6 }""")]
    [InlineData("""{ "playoff_week_start":0, "playoff_teams":6, "playoff_round_type":0 }""")]
    [InlineData("""{ "playoff_week_start":15, "playoff_teams":0, "playoff_round_type":0 }""")]
    [InlineData("""{ "playoff_week_start":17, "playoff_teams":6, "playoff_round_type":0 }""")]
    public async Task GetPlayoffsAsync_Has_No_Bracket_Without_Playoffs_It_Can_Show(string settings)
    {
        var routes = PlayoffRoutes();
        routes["v1/league/demo-league"] = PlayoffLeague(settings);
        var (sut, stub, http) = BuildProviderWithStub(routes);
        using var ownedHttp = http;

        var playoffs = await sut.GetPlayoffsAsync("demo-league");

        Assert.Null(playoffs.Bracket);
        Assert.DoesNotContain(Bracket, stub.RequestedPaths);
    }

    [Theory]
    [InlineData("pre", 2026)]
    [InlineData("off", 2026)]
    [InlineData("regular", 2027)] // next season's league, not started
    public async Task GetPlayoffsAsync_Has_No_Bracket_Outside_The_Leagues_Playoffs(
        string type,
        int season
    )
    {
        var routes = PlayoffRoutes();
        routes["v1/state/nfl"] = NflState(16, type);
        routes["v1/league/demo-league"] = PlayoffLeague(season: season);

        Assert.Null(await PlayoffsAsync(routes));
    }

    [Theory]
    [InlineData("post", 2026)]
    [InlineData("pre", 2025)] // last season's league, never rolled over
    public async Task GetPlayoffsAsync_Keeps_A_Finished_Seasons_Bracket(string type, int season)
    {
        var routes = PlayoffRoutes();
        routes["v1/state/nfl"] = NflState(1, type);
        routes["v1/league/demo-league"] = PlayoffLeague(season: season);

        var bracket = await PlayoffsAsync(routes);

        Assert.All(bracket!.Rounds, r => Assert.Equal(PlayoffStatus.Final, r.Status));
    }

    [Theory]
    [InlineData(Bracket)]
    [InlineData("v1/league/demo-league/rosters")]
    [InlineData("v1/league/demo-league/matchups/16")]
    [InlineData("v1/league/demo-league")]
    public async Task GetPlayoffsAsync_Throws_When_A_Read_Finds_Nothing(string path)
    {
        var routes = PlayoffRoutes();
        routes.Remove(path);
        var (sut, stub, http) = BuildProviderWithStub(routes);
        using var ownedHttp = http;
        stub.AddJson(path, "{}", System.Net.HttpStatusCode.NotFound);

        await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            sut.GetPlayoffsAsync("demo-league")
        );
    }

    [Theory]
    [InlineData("v1/state/nfl", """{ "season_type":"regular", "week":16 }""")]
    [InlineData("v1/league/demo-league/matchups/16", "[]")]
    [InlineData(Bracket, "[]")]
    // no game for the final
    [InlineData(Bracket, """[ { "m":1, "r":1, "t1":1, "t2":2 } ]""")]
    // a final whose feeding games are not listed
    [InlineData(Bracket, """[ { "m":6, "r":3, "p":1, "t1_from":{"w":3}, "t2_from":{"w":4} } ]""")]
    // a side with neither a team nor a link
    [InlineData(Bracket, """[ { "m":6, "r":3, "p":1 } ]""")]
    // a repeated match
    [InlineData(
        Bracket,
        """[ { "m":1, "r":1, "t1":1, "t2":2 }, { "m":1, "r":1, "t1":3, "t2":4 } ]"""
    )]
    // rounds the bracket does not have
    [InlineData(Bracket, """[ { "m":1, "r":4, "t1":1, "t2":2 } ]""")]
    [InlineData(Bracket, """[ { "m":6, "r":0, "p":1, "t1":1, "t2":2 } ]""")]
    // a team that is not a whole number
    [InlineData(Bracket, """[ { "m":6, "r":3, "p":1, "t1":1.5, "t2":2 } ]""")]
    [InlineData(Bracket, """[ { "m":6, "r":3, "p":1, "t1":"1", "t2":2 } ]""")]
    [InlineData(Bracket, """[ { "m":6, "r":3, "p":1, "t1":{"w":"x"}, "t2":2 } ]""")]
    // a match number that is not one, and an empty entry
    [InlineData(Bracket, """[ { "m":"six", "r":3 } ]""")]
    [InlineData(Bracket, "[null]")]
    // a roster listed twice
    [InlineData(
        "v1/league/demo-league/matchups/16",
        """[ { "roster_id":1, "points":1 }, { "roster_id":1, "points":2 } ]"""
    )]
    [InlineData("v1/league/demo-league/rosters", """[ { "roster_id":1 }, { "roster_id":1 } ]""")]
    // a round short of its games
    [InlineData(Bracket, """[ { "m":6, "r":3, "p":1, "t1":1, "t2":2 } ]""")]
    public async Task GetPlayoffsAsync_Throws_On_A_Payload_It_Cannot_Read(
        string path,
        string payload
    )
    {
        var routes = PlayoffRoutes();
        routes[path] = payload;
        var (sut, _, http) = BuildProviderWithStub(routes);
        using var ownedHttp = http;

        await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            sut.GetPlayoffsAsync("demo-league")
        );
    }

    [Fact]
    public async Task GetPlayoffsAsync_Throws_When_A_Game_Waits_On_One_That_Is_Not_Listed()
    {
        var routes = PlayoffRoutes(
            bracket: SixTeamBracket
                .Replace("\"t2_from\":{\"l\":2}", "\"t2_from\":{\"l\":9}", StringComparison.Ordinal)
                .Replace("\"t1\":4, \"t2\":6, ", "\"t1\":4, ", StringComparison.Ordinal)
        );

        await Assert.ThrowsAsync<ProviderUnavailableException>(() => PlayoffsAsync(routes));
    }

    [Fact]
    public async Task GetPlayoffsAsync_Throws_When_The_Regular_Season_Names_No_Week()
    {
        var routes = PlayoffRoutes();
        routes["v1/state/nfl"] = """{ "season_type":"regular", "season":"2026" }""";

        await Assert.ThrowsAsync<ProviderUnavailableException>(() => PlayoffsAsync(routes));
    }

    [Fact]
    public async Task GetPlayoffsAsync_Shows_A_Decided_Final_Once_Its_Week_Is_Over()
    {
        var routes = PlayoffRoutes(
            week: 18,
            bracket: """
            [
              { "m":1, "r":1, "t1":4, "t2":5, "w":5 },
              { "m":2, "r":1, "t1":3, "t2":6, "w":3 },
              { "m":3, "r":2, "t1":1, "t2":5, "t2_from":{"w":1}, "w":1 },
              { "m":4, "r":2, "t1":2, "t2":3, "t2_from":{"w":2}, "w":2 },
              { "m":6, "r":3, "p":1, "t1":1, "t2":2, "t1_from":{"w":3}, "t2_from":{"w":4}, "w":2 },
              { "m":7, "r":3, "p":3, "t1":5, "t2":3, "t1_from":{"l":3}, "t2_from":{"l":4}, "w":3 }
            ]
            """
        );
        routes["v1/league/demo-league/matchups/17"] = Week((1, "0"), (2, "131.5"));

        var bracket = await PlayoffsAsync(routes);

        var final = Assert.Single(bracket!.Rounds[2].Games);
        Assert.Equal(PlayoffStatus.Final, bracket.Rounds[2].Status);
        Assert.Equal("r2", final.WinnerTeamId);
        Assert.False(final.ThisWeek);
        Assert.Equal(["1:r1:0", "2:r2:131.5"], Spots(final));
        var third = Assert.Single(bracket.PlacementGames);
        Assert.Equal(3, third.Place);
        Assert.Equal("r3", third.WinnerTeamId);
        Assert.Equal(["5:r5:105", "3:r3:103"], Spots(third));
    }

    [Fact]
    public async Task GetPlayoffsAsync_Lays_Out_An_Eight_Team_Bracket()
    {
        var routes = PlayoffRoutes(
            week: 15,
            bracket: """
            [
              { "m":1, "r":1, "t1":1, "t2":8 },
              { "m":2, "r":1, "t1":4, "t2":5 },
              { "m":3, "r":1, "t1":2, "t2":7 },
              { "m":4, "r":1, "t1":3, "t2":6 },
              { "m":5, "r":2, "t1_from":{"w":1}, "t2_from":{"w":2} },
              { "m":6, "r":2, "t1_from":{"w":3}, "t2_from":{"w":4} },
              { "m":7, "r":2, "t1_from":{"l":1}, "t2_from":{"l":2} },
              { "m":8, "r":2, "t1_from":{"l":3}, "t2_from":{"l":4} },
              { "m":9, "r":3, "p":1, "t1_from":{"w":5}, "t2_from":{"w":6} },
              { "m":10, "r":3, "p":3, "t1_from":{"l":5}, "t2_from":{"l":6} },
              { "m":11, "r":3, "p":5, "t1_from":{"w":7}, "t2_from":{"w":8} },
              { "m":12, "r":3, "p":7, "t1_from":{"l":7}, "t2_from":{"l":8} }
            ]
            """
        );
        routes["v1/league/demo-league"] = PlayoffLeague(
            """{ "playoff_week_start":15, "playoff_teams":8, "playoff_round_type":0 }"""
        );

        var bracket = await PlayoffsAsync(routes);

        Assert.Equal([4, 2, 1], bracket!.Rounds.Select(r => r.Games.Count));
        Assert.Equal([1, 8], bracket.Rounds[0].Games[0].Spots.Select(s => s.Seed));
        Assert.Equal([null, null, 3, 5, 7], bracket.PlacementGames.Select(g => g.Place));
        Assert.Equal(["Winner:p1", "Winner:p2"], Spots(bracket.PlacementGames[3]));
    }

    [Fact]
    public async Task GetMatchupAsync_Scores_Both_Teams_And_Reads_A_Zero_As_No_Score()
    {
        var routes = MatchupRoutes();
        routes["v1/league/demo-league/matchups/15"] = """
            [ { "roster_id":1, "matchup_id":1, "points":0.0 },
              { "roster_id":2, "matchup_id":1, "points":88.4, "custom_points":91.5 } ]
            """;
        var (sut, _, http) = BuildProviderWithStub(routes);
        using var ownedHttp = http;

        var matchup = await sut.GetMatchupAsync("demo-league", "r1");

        Assert.Equal(new MatchupScores(null, 91.5m), matchup.Scores);
    }
}
