namespace FantasyFootball.Application.Ownership;

/// <summary>Which Configured league an answer is about.</summary>
public sealed record LeagueRef(string Provider, string LeagueId, string LeagueName)
{
    public static LeagueRef Of(LeagueRosterSnapshotLeague league) =>
        new(league.Provider, league.LeagueId, league.LeagueName);
}
