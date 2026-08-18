namespace FantasyFootball.Application.Ownership;

/// <summary>
/// Compact cross-league availability of a player, scanned across the configured leagues.
/// Distinct from full ownership detail (league/team/owner per league).
/// </summary>
public enum OwnershipAvailability
{
    /// <summary>Ownership could not be determined for any configured league.</summary>
    Unknown,

    /// <summary>Owned in zero of the configured leagues we could check.</summary>
    Available,

    /// <summary>Owned in some, but fewer than all, of the configured leagues we could check.</summary>
    AvailableInSome,

    /// <summary>Owned in every configured league we could check.</summary>
    Owned,
}

/// <summary>
/// A configured league where the player is rostered, kept lightweight for scanning.
/// The full owner workflow (GET /api/players/{id}/ownership) remains the source for owner names.
/// </summary>
public sealed record OwnedLeagueRef(
    string Provider,
    string LeagueId,
    string LeagueName,
    string? TeamName
);

/// <summary>
/// The compact ownership summary attached to a trending player.
/// Availability is derived from the configured leagues whose ownership we could actually check;
/// <see cref="UnavailableLeagues"/> surfaces how many were degraded so a partial answer is honest
/// rather than hidden. <see cref="AsOfUtc"/> is the ownership snapshot time, reported separately
/// from the trending signal's own freshness.
/// </summary>
public sealed record OwnershipSummary(
    OwnershipAvailability Availability,
    int OwnedLeagues,
    int CheckedLeagues,
    int UnavailableLeagues,
    IReadOnlyList<OwnedLeagueRef> OwnedIn,
    DateTimeOffset? AsOfUtc
)
{
    public static OwnershipSummary From(
        int ownedLeagues,
        int checkedLeagues,
        int unavailableLeagues,
        IReadOnlyList<OwnedLeagueRef> ownedIn,
        DateTimeOffset? asOfUtc
    ) =>
        new(
            Derive(ownedLeagues, checkedLeagues),
            ownedLeagues,
            checkedLeagues,
            unavailableLeagues,
            ownedIn,
            asOfUtc
        );

    /// <summary>
    /// Maps owned/checked counts to an availability state. Uses the leagues we could check as the
    /// denominator so a provider outage degrades one league without hiding the rest.
    /// </summary>
    public static OwnershipAvailability Derive(int ownedLeagues, int checkedLeagues)
    {
        if (checkedLeagues <= 0)
            return OwnershipAvailability.Unknown;
        if (ownedLeagues <= 0)
            return OwnershipAvailability.Available;
        if (ownedLeagues >= checkedLeagues)
            return OwnershipAvailability.Owned;
        return OwnershipAvailability.AvailableInSome;
    }
}
