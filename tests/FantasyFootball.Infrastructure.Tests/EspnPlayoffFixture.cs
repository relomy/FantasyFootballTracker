using System.Text.Json;
using System.Text.Json.Nodes;

namespace FantasyFootball.Infrastructure.Tests;

/// <summary>
/// An invented ESPN playoff payload (mMatchupScore, mSettings, mTeam, mStandings): team id N holds
/// seed N and is named "Team N". Six playoff teams of eight, playoffs from week 15.
/// </summary>
internal sealed class EspnPlayoffFixture
{
    public const string Bracket = "WINNERS_BRACKET";
    public const string Placement = "WINNERS_CONSOLATION_LADDER";
    public const string Missed = "LOSERS_CONSOLATION_LADDER";

    private readonly List<JsonNode> _games = [];

    public int CurrentWeek { get; init; } = 16;
    public int RegularWeeks { get; init; } = 14;
    public int PlayoffTeams { get; init; } = 6;
    public bool Reseed { get; init; }
    public bool NoConsolation { get; init; }
    public int WeeksPerRound { get; init; } = 1;

    /// <summary>A played game: final scores, and ESPN's winner word.</summary>
    public EspnPlayoffFixture Played(
        int week,
        int home,
        int away,
        decimal homeScore,
        decimal awayScore,
        string winner,
        string tier = Bracket
    ) => Add(week, tier, winner, Side(home, homeScore, null), Side(away, awayScore, null));

    /// <summary>A game in progress: totalPoints is still 0 and the running score is live.</summary>
    public EspnPlayoffFixture Live(
        int week,
        int home,
        int away,
        decimal homeScore,
        decimal awayScore,
        string tier = Bracket
    ) => Add(week, tier, "UNDECIDED", Side(home, 0, homeScore), Side(away, 0, awayScore));

    /// <summary>A game ESPN lists before any score.</summary>
    public EspnPlayoffFixture Listed(int week, int home, int away, string tier = Bracket) =>
        Add(week, tier, "UNDECIDED", Side(home, 0, null), Side(away, 0, null));

    /// <summary>A bye has no away side, and ESPN never names it a winner.</summary>
    public EspnPlayoffFixture Bye(int week, int home) =>
        Add(week, Bracket, "UNDECIDED", Side(home, 100, null), null);

    /// <summary>Six teams, round 1 played (5 and 6 win), semifinals in progress.</summary>
    public static EspnPlayoffFixture SemifinalsLive(bool reseed = false) =>
        new EspnPlayoffFixture { Reseed = reseed }
            .Bye(15, 1)
            .Played(15, 4, 5, 90.5m, 101.25m, "AWAY")
            .Played(15, 3, 6, 80, 120, "AWAY")
            .Bye(15, 2)
            .Played(15, 7, 8, 70, 60, "HOME", Missed)
            .Live(16, 1, 5, 40.5m, 55)
            .Live(16, 2, 6, 61, 33)
            .Live(16, 3, 4, 20, 10, Placement)
            .Live(16, 7, 8, 1, 2, Missed);

    public string Json()
    {
        var teams = Enumerable
            .Range(1, 8)
            .Select(id => new
            {
                id,
                name = $"Team {id}",
                playoffSeed = id,
            });
        var periods = Enumerable.Range(1, RegularWeeks + 4).ToDictionary(p => $"{p}", WeeksOf);
        return JsonSerializer.Serialize(
            new
            {
                status = new { currentMatchupPeriod = CurrentWeek },
                settings = new
                {
                    scheduleSettings = new
                    {
                        matchupPeriodCount = RegularWeeks,
                        matchupPeriods = periods,
                        playoffTeamCount = PlayoffTeams,
                        playoffReseed = Reseed,
                        consolationLadderDisabled = NoConsolation,
                    },
                },
                teams,
                schedule = _games,
            }
        );
    }

    private int[] WeeksOf(int period)
    {
        if (period <= RegularWeeks)
            return [period];
        var first = RegularWeeks + 1 + (period - RegularWeeks - 1) * WeeksPerRound;
        return Enumerable.Range(first, WeeksPerRound).ToArray();
    }

    private static JsonObject Side(int teamId, decimal total, decimal? live)
    {
        var side = new JsonObject { ["teamId"] = teamId, ["totalPoints"] = total };
        if (live is { } score)
            side["totalPointsLive"] = score;
        return side;
    }

    private EspnPlayoffFixture Add(
        int week,
        string tier,
        string winner,
        JsonObject home,
        JsonObject? away
    )
    {
        var game = new JsonObject
        {
            ["matchupPeriodId"] = week,
            ["playoffTierType"] = tier,
            ["winner"] = winner,
            ["home"] = home,
        };
        if (away is not null)
            game["away"] = away;
        _games.Add(game);
        return this;
    }
}
