namespace FantasyFootball.Application.WaiverRanks;

/// <summary>This week's Waiver rankings of one Expert panel, seen through the configured leagues (docs/adr/0006).</summary>
public interface IWaiverRanks
{
    /// <summary>
    /// Each position's Waiver ranking by <paramref name="panel"/> for Sleeper's current NFL week.
    /// Having none to show is a state of the answer, not an exception.
    /// </summary>
    /// <exception cref="ArgumentException">The module has no feed for <paramref name="panel"/>.</exception>
    Task<WaiverRanksDto> GetAsync(ExpertPanel panel, CancellationToken ct = default);
}
