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
        if (home == teamId)
            return Paired(period, away, entry.HomePoints, entry.AwayPoints, entry.Winner);
        return away == teamId
            ? Paired(period, home, entry.AwayPoints, entry.HomePoints, entry.Winner)
            : null;
    }

    private static EspnPairing Paired(
        int period,
        int opponentId,
        EspnSidePoints yours,
        EspnSidePoints theirs,
        string? winner
    )
    {
        var over = winner is "HOME" or "AWAY" or "TIE";
        return new(
            period,
            opponentId,
            new MatchupScores(EspnScore.Of(yours, over), EspnScore.Of(theirs, over))
        );
    }
}
