namespace FantasyFootball.Application.WaiverRanks;

/// <summary>This week's Waiver rankings, seen through the configured leagues (docs/adr/0006).</summary>
public interface IWaiverRanks
{
    /// <summary>
    /// Each position's Waiver ranking for Sleeper's current NFL week. Having none to show is a
    /// state of the answer, not an exception.
    /// </summary>
    Task<WaiverRanksDto> GetAsync(CancellationToken ct = default);
}
