using System.Globalization;
using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>Reads an ESPN schedule: who a team plays in a matchup period, and the score.</summary>
internal static class EspnMatchups
{
    /// <summary>
    /// Who <paramref name="teamId"/> plays in <paramref name="period"/> and the score; no opponent
    /// when it has no entry that period or is on a bye (a home side with no away side).
    /// </summary>
    public static EspnPairing PairingOf(EspnSchedule schedule, int period, string teamId)
    {
        var mine = int.TryParse(teamId, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? id
            : (int?)null;
        return schedule
            .Entries.Where(e => e.MatchupPeriodId == period)
            .Select(e => Seen(e, period, mine))
            .FirstOrDefault(p => p is not null)
            ?? new EspnPairing(period, null, null);
    }

    // The entry from the team's side; null when it isn't one of two playing it.
    private static EspnPairing? Seen(EspnScheduleEntry entry, int period, int? teamId)
    {
        if (entry is not { HomeTeamId: { } home, AwayTeamId: { } away })
            return null;
        var result = EspnScore.Read(entry.Winner, entry.HomePoints, entry.AwayPoints);
        if (home == teamId)
            return new(period, away, new MatchupScores(result.HomeScore, result.AwayScore));
        return away == teamId
            ? new EspnPairing(period, home, new MatchupScores(result.AwayScore, result.HomeScore))
            : null;
    }
}
