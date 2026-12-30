using System.Globalization;
using System.Text.Json;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>A league's playoffs as ESPN sends them, once they have started.</summary>
internal sealed class EspnPlayoffSeason
{
    private const string Bracket = "WINNERS_BRACKET";
    private const string Placement = "WINNERS_CONSOLATION_LADDER";

    private readonly Dictionary<string, int[]> _weeks;
    private readonly Dictionary<int, int> _seeds;
    private readonly EspnLeagueView _league;
    private readonly IReadOnlyList<EspnPlayoffEntry> _schedule;

    private EspnPlayoffSeason(EspnPlayoffPayload payload, int currentPeriod)
    {
        var settings = payload.Settings!.ScheduleSettings!;
        CurrentPeriod = currentPeriod;
        RegularPeriods = settings.MatchupPeriodCount!.Value;
        PlayoffTeams = settings.PlayoffTeamCount!.Value;
        Reseed = settings.PlayoffReseed;
        Consolation = !settings.ConsolationLadderDisabled;
        _weeks = settings.MatchupPeriods ?? [];
        _schedule = payload.Schedule ?? throw Missing("schedule");
        var teams = payload.Teams ?? throw Missing("teams");
        _seeds = teams
            .Where(t => t.PlayoffSeed is > 0)
            .ToDictionary(t => t.Id, t => t.PlayoffSeed!.Value);
        _league = EspnLeagueView.From(
            new EspnLeagueWebsite { Teams = teams, Members = payload.Members }
        );
    }

    public int CurrentPeriod { get; }
    public int RegularPeriods { get; }
    public int PlayoffTeams { get; }
    public bool Reseed { get; }
    public bool Consolation { get; }

    internal static EspnPlayoffSeason? From(EspnPlayoffPayload payload)
    {
        var settings = payload.Settings?.ScheduleSettings;
        if (
            payload.Status?.CurrentMatchupPeriod is not { } current
            || settings?.MatchupPeriodCount is not { } regular
            || settings.PlayoffTeamCount is not { } playoffTeams
        )
            throw Missing("status or scheduleSettings");

        var started = current > regular && playoffTeams > 1;
        return started ? new EspnPlayoffSeason(payload, current) : null;
    }

    private static JsonException Missing(string part) =>
        new($"The ESPN playoff payload has no {part}.");

    /// <summary>The NFL weeks a matchup period covers.</summary>
    public IReadOnlyList<int> Weeks(int period) =>
        _weeks.TryGetValue(period.ToString(CultureInfo.InvariantCulture), out var weeks)
            ? weeks
            : [period];

    public int Seed(int teamId) =>
        _seeds.TryGetValue(teamId, out var seed) ? seed : throw Missing($"seed for team {teamId}");

    public string TeamName(int teamId) => _league.TeamName(teamId);

    public IReadOnlyList<EspnPlayoffEntry> BracketGames(int period) => Games(period, Bracket);

    public IReadOnlyList<EspnPlayoffEntry> PlacementGames(int period) => Games(period, Placement);

    private List<EspnPlayoffEntry> Games(int period, string tier) =>
        _schedule.Where(e => e.MatchupPeriodId == period && e.PlayoffTierType == tier).ToList();
}

internal sealed class EspnPlayoffPayload
{
    public EspnPlayoffStatus? Status { get; set; }
    public EspnPlayoffSettings? Settings { get; set; }
    public EspnTeamStub[]? Teams { get; set; }
    public EspnMember[]? Members { get; set; }
    public List<EspnPlayoffEntry>? Schedule { get; set; }
}

internal sealed class EspnPlayoffStatus
{
    public int? CurrentMatchupPeriod { get; set; }
}

internal sealed class EspnPlayoffSettings
{
    public EspnScheduleSettings? ScheduleSettings { get; set; }
}

internal sealed class EspnScheduleSettings
{
    public int? MatchupPeriodCount { get; set; }
    public Dictionary<string, int[]>? MatchupPeriods { get; set; }
    public int? PlayoffTeamCount { get; set; }
    public bool PlayoffReseed { get; set; }
    public bool ConsolationLadderDisabled { get; set; }
}

/// <summary>One game of the schedule. A bye has no away side.</summary>
internal sealed class EspnPlayoffEntry
{
    public int MatchupPeriodId { get; set; }
    public string? PlayoffTierType { get; set; }
    public string? Winner { get; set; } // "HOME" | "AWAY" | "TIE" | "UNDECIDED"
    public EspnPlayoffSide? Home { get; set; }
    public EspnPlayoffSide? Away { get; set; }
}

internal sealed class EspnPlayoffSide
{
    public int TeamId { get; set; }
    public decimal? TotalPoints { get; set; } // 0 while the week is in progress
    public decimal? TotalPointsLive { get; set; } // only while the week is in progress
}
