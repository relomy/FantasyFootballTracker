namespace FantasyFootball.Application.WaiverRanks;

/// <summary>This week's Waiver ranking, seen through the configured leagues (docs/adr/0006).</summary>
public interface IWaiverRanks
{
    /// <summary>
    /// The Waiver ranking for Sleeper's current NFL week. Throws
    /// <see cref="Errors.ProviderUnavailableException"/> when there is none to read: no API key, no
    /// regular-season week, or a failed fetch.
    /// </summary>
    Task<WaiverRanksDto> GetAsync(CancellationToken ct = default);
}
