using FantasyFootball.Application.Ownership;
using static FantasyFootball.Infrastructure.Tests.Sleeper.SleeperFixture;

namespace FantasyFootball.Infrastructure.Tests.Sleeper;

// The Sleeper waiver status of a player on no roster, one row per rule, from the research
// (wiki 2026-12-05-waiver-status-research, steps 2-7) as checked live across 13 leagues
// (wiki issue172-pr3-sleeper-evidence). Week 13 of 2026: Wed Dec 2 to Tue Dec 8, Pacific
// Standard Time, so 00:00 PT is 08:00 UTC. The bitmask decode is an inference nobody documents:
// if the Sleeper app ever disagrees, fix the decoder and this table together.
public sealed class SleeperWaiverStatusTableTests : IDisposable
{
    // Daily waivers Mon-Fri (1364: Sun 0, Mon-Fri 1, Sat 0), runs 00:00 PT, weekly run Wednesday.
    private static readonly Shape Weekdays = new(Daily: 1, Mask: 1364);

    // Daily waivers Mon-Sat (5460), the other configured shape, clearing after one day.
    private static readonly Shape MonToSat = new(Daily: 1, Mask: 5460, ClearDays: 1);

    // Weekly waivers only: a release clears to the minute, the game lock at Wednesday 00:00 PT.
    private static readonly Shape Weekly = new(Daily: 0);

    // Weekly waivers run Sunday (waiver_day_of_week 6) or Monday (0) at 00:00 PT.
    private static readonly Shape OnSunday = new(Daily: 0, WeeklyDay: 6);
    private static readonly Shape OnMonday = new(Daily: 0, WeeklyDay: 0);

    private static readonly DateTimeOffset Thursday = Pt(12, 3, 12);
    private static readonly DateTimeOffset Saturday = Pt(12, 5, 12);
    private static readonly WaiverStatus Free = new WaiverStatus.FreeAgent();

    private static WaiverStatus Until(DateTimeOffset clears) => new WaiverStatus.OnWaivers(clears);

    private static readonly Dictionary<string, Row> Rows = new Row[]
    {
        // Step 4: the daily calendar.
        new("waiver day: on waivers until the next run", Weekdays, Thursday, Until(Utc(12, 4, 8))),
        new("free-agent day: a free agent", Weekdays, Saturday, Free),
        new("code 3 day: unknown", new(1, Mask: 13655), Saturday, null),
        new("code 2 day: unknown", new(1, Mask: 6485, Hour: 6), Pt(12, 4, 12), null),
        // Step 5: the game lock. A player whose game began after the league's last weekly run is
        // on waivers until its next one (teams and game days: SleeperFixture.Weeks12To14).
        new(
            "game started on a free-agent day: the weekly run",
            Weekdays,
            Saturday,
            Until(Utc(12, 9, 8)),
            GameStart.Started,
            Team: "DET"
        ),
        new(
            "game started on a waiver day: the weekly run",
            Weekdays,
            Thursday,
            Until(Utc(12, 9, 8)),
            GameStart.Started,
            Team: "DET"
        ),
        new(
            "no game source on a free-agent day: unknown",
            Weekdays,
            Saturday,
            null,
            GameStart.Unknown
        ),
        new(
            "no game source on a waiver day: no clear time",
            Weekdays,
            Thursday,
            new WaiverStatus.OnWaivers(null),
            GameStart.Unknown
        ),
        new(
            "weekly league, game started: the weekly run",
            Weekly,
            Saturday,
            Until(Utc(12, 9, 8)),
            GameStart.Started,
            Team: "DET"
        ),
        new("Wednesday weekly run: last week's games were cleared", Weekly, Saturday, Free),
        new(
            "Sunday weekly run: last Sunday's game holds until the next",
            OnSunday,
            Thursday,
            Until(Utc(12, 6, 8))
        ),
        new("Sunday weekly run: a bye last week, no lock", OnSunday, Thursday, Free, Team: "LAR"),
        new(
            "Sunday weekly run: Thursday's game came before it",
            OnSunday,
            Pt(12, 7, 12),
            Free,
            GameStart.Started,
            Team: "DET"
        ),
        new(
            "Sunday weekly run: Sunday's game came after it",
            OnSunday,
            Pt(12, 7, 12),
            Until(Utc(12, 13, 8)),
            GameStart.Started
        ),
        new(
            "Monday weekly run: Monday night's game holds until the next",
            OnMonday,
            Saturday,
            Until(Utc(12, 7, 8)),
            Team: "MIA"
        ),
        new("Monday weekly run: Sunday's game came before it", OnMonday, Saturday, Free),
        // The earliest kickoff is 09:30 ET (NflTime.EarliestKickoff) and runs are on the hour:
        // 07:00 PT is 10:00 ET, the first run after it, and 06:00 PT is 09:00 ET, the last before.
        new(
            "weekly run on game day, first hour after 09:30 ET: unknown",
            new(1, Hour: 7, WeeklyDay: 6),
            Pt(12, 7, 12),
            null,
            GameStart.Started
        ),
        new(
            "weekly run on game day, last hour before 09:30 ET: the game is locked",
            new(1, Hour: 6, WeeklyDay: 6),
            Pt(12, 7, 12),
            Until(Utc(12, 13, 14)),
            GameStart.Started
        ),
        new(
            "week turned over before a 06:00 weekly run: last week's lock holds",
            new(1, Hour: 6),
            Pt(12, 9, 3),
            Until(Utc(12, 9, 14)),
            Week: 14
        ),
        new(
            "week turned over, a bye last week: a free agent",
            new(1, Hour: 6),
            Pt(12, 9, 3),
            Free,
            Team: "NE",
            Week: 14
        ),
        new("after that weekly run: a free agent", new(1, Hour: 6), Pt(12, 9, 7), Free, Week: 14),
        // Step 3: releases. Two days: due Sat 09:00, after Saturday's run, so Tuesday's.
        new(
            "clear days 2: the first run after",
            Weekdays,
            Saturday,
            Until(Utc(12, 8, 8)),
            Moves: [Move.Drop("p", 1, Pt(12, 3, 10))]
        ),
        new(
            "clear days 1: cleared at Saturday's run",
            Weekdays with
            {
                ClearDays = 1,
            },
            Saturday,
            Free,
            Moves: [Move.Drop("p", 1, Pt(12, 3, 10))]
        ),
        new(
            "waiver day: the later of the run and the release",
            Weekdays,
            Thursday,
            Until(Utc(12, 8, 8)),
            Moves: [Move.Drop("p", 1, Pt(12, 3, 10))]
        ),
        // A claim at Saturday's 00:05 run drops p; one day less the hour lead is Sunday's run.
        new(
            "a drop at a run clears a day later, at the run",
            MonToSat,
            Pt(12, 6, 12),
            Free,
            Moves:
            [
                new(
                    "waiver",
                    Pt(12, 5, 0, 5),
                    Adds: new() { ["q"] = 1 },
                    Drops: new() { ["p"] = 1 }
                ),
            ]
        ),
        new(
            "24-hour rule: a free-agent add dropped the same day is free",
            Weekdays,
            Saturday,
            Free,
            Moves: [Move.FreeAgentAdd("p", 1, Pt(12, 5, 8)), Move.Drop("p", 1, Pt(12, 5, 10))]
        ),
        new(
            "24-hour rule: not after a claim",
            Weekdays,
            Saturday,
            Until(Utc(12, 8, 8)),
            Moves: [Move.Claim("p", 1, Pt(12, 5, 0)), Move.Drop("p", 1, Pt(12, 5, 10))]
        ),
        new(
            "drop, re-add, drop: the latest release",
            MonToSat,
            Pt(12, 6, 12),
            Until(Utc(12, 8, 8)),
            Moves:
            [
                Move.Drop("p", 1, Pt(12, 3, 10)),
                Move.Claim("p", 2, Pt(12, 4, 0)),
                Move.Drop("p", 2, Pt(12, 5, 10)),
            ]
        ),
        new(
            "re-added yet on no roster: unknown",
            Weekdays,
            Saturday,
            null,
            Moves: [Move.Drop("p", 1, Pt(12, 3, 10)), Move.FreeAgentAdd("p", 2, Pt(12, 5, 9))]
        ),
        new(
            "dropped to make room in a trade: released",
            Weekdays,
            Saturday,
            Until(Utc(12, 8, 8)),
            Moves: [Trade(Pt(12, 3, 10))]
        ),
        new(
            "traded, then on no roster: unknown",
            Weekdays,
            Saturday,
            null,
            Player: "a",
            Moves: [Trade(Pt(12, 3, 10))]
        ),
        new(
            "weekly league: a release clears to the minute",
            Weekly,
            Pt(12, 5, 8, 59),
            Until(Utc(12, 5, 17)),
            Moves: [Move.Drop("p", 1, Pt(12, 3, 10))]
        ),
        new(
            "weekly league: cleared at that minute",
            Weekly,
            Pt(12, 5, 9),
            Free,
            Moves: [Move.Drop("p", 1, Pt(12, 3, 10))]
        ),
        // Step 6: the off-season has the daily calendar and releases, no game lock.
        new(
            "off-season free-agent day: a free agent",
            Weekdays,
            Saturday,
            Free,
            GameStart.Unknown,
            Season: "off"
        ),
        new(
            "off-season waiver day: the next run",
            Weekdays,
            Thursday,
            Until(Utc(12, 4, 8)),
            GameStart.Unknown,
            Season: "off"
        ),
        // Pacific time and its DST changes (Nov 1 and Mar 8, 2026), for a player without a team.
        new(
            "before fall-back: 00:00 PDT",
            MonToSat,
            Pt(10, 31, 12),
            Until(Utc(11, 1, 7)),
            Team: "FA"
        ),
        new(
            "after fall-back: 00:00 PST",
            MonToSat,
            Pt(11, 2, 12),
            Until(Utc(11, 3, 8)),
            Team: "FA"
        ),
        new(
            "spring-forward skips 02:00: 03:00 PDT",
            new(1, Mask: 4096, Hour: 2),
            Pt(3, 7, 12),
            Until(Utc(3, 8, 10)),
            Season: "off"
        ),
    }.ToDictionary(r => r.Name);

    public static TheoryData<string> Names => [.. Rows.Keys];

    private readonly SleeperFixture _sleeper = new();

    public void Dispose() => _sleeper.Dispose();

    [Theory]
    [MemberData(nameof(Names))]
    public async Task The_status_follows_the_league_rules(string name)
    {
        var row = Rows[name];
        _sleeper.ServeState(row.Season, row.Week);
        _sleeper.ServeLeague(
            row.League.Daily,
            row.League.Mask,
            row.League.Hour,
            row.League.ClearDays,
            row.League.WeeklyDay
        );
        _sleeper.ServeEmptyRounds(1, 12, 14);
        _sleeper.ServeRound(13, row.Moves ?? []);
        _sleeper.Teams[row.Player] = row.Team;
        _sleeper.Games.Answers[row.Player] = row.Game;
        _sleeper.Clock.Now = row.Now;

        var statuses = await _sleeper.Lookup().GetAsync(League, [row.Player]);

        Assert.Equal(row.Expected, statuses.GetValueOrDefault(row.Player));
    }

    // Players a and b swap teams; team 2 drops p to make room.
    private static Move Trade(DateTimeOffset at) =>
        new(
            "trade",
            at,
            Adds: new() { ["a"] = 2, ["b"] = 1 },
            Drops: new()
            {
                ["a"] = 1,
                ["b"] = 2,
                ["p"] = 2,
            }
        );

    private sealed record Shape(
        int Daily,
        int Mask = 0,
        int Hour = 0,
        int ClearDays = 2,
        int WeeklyDay = 2
    );

    private sealed record Row(
        string Name,
        Shape League,
        DateTimeOffset Now,
        WaiverStatus? Expected,
        GameStart Game = GameStart.NotStarted,
        Move[]? Moves = null,
        string Player = "p",
        string Season = "regular",
        string Team = "KC",
        int Week = 13
    );
}
