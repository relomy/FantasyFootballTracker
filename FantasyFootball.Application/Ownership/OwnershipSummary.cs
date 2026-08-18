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

    /// <summary>Owned in some, but not verifiably all, of the configured leagues.</summary>
    AvailableInSome,

    /// <summary>Owned in every configured league, all of which were verified.</summary>
    Owned,
}

/// <summary>A configured league, kept lightweight for scanning and tooltips.</summary>
public sealed record LeagueRef(string Provider, string LeagueId, string LeagueName);

/// <summary>
/// A configured league where the player is rostered. The full owner workflow
/// (GET /api/players/{id}/ownership) remains the source for owner names.
/// </summary>
public sealed record OwnedLeagueRef(
    string Provider,
    string LeagueId,
    string LeagueName,
    string? TeamName
);

/// <summary>
/// The compact ownership summary attached to a trending player. Availability is derived from the
/// configured leagues whose ownership we could actually check; <see cref="UnavailableLeagues"/>
/// surfaces how many were degraded so a partial answer is honest rather than hidden.
/// <see cref="OwnedIn"/> and <see cref="AvailableIn"/> name the leagues behind an
/// <c>AvailableInSome</c>/<c>Owned</c> state for tooltips. <see cref="AsOfUtc"/> is the ownership
/// snapshot time, reported separately from the trending signal's own freshness.
/// </summary>
public sealed record OwnershipSummary(
    OwnershipAvailability Availability,
    int OwnedLeagues,
    int CheckedLeagues,
    int UnavailableLeagues,
    IReadOnlyList<OwnedLeagueRef> OwnedIn,
    IReadOnlyList<LeagueRef> AvailableIn,
    DateTimeOffset? AsOfUtc
)
{
    public static OwnershipSummary From(
        int ownedLeagues,
        int checkedLeagues,
        int unavailableLeagues,
        IReadOnlyList<OwnedLeagueRef> ownedIn,
        IReadOnlyList<LeagueRef> availableIn,
        DateTimeOffset? asOfUtc
    ) =>
        new(
            Derive(ownedLeagues, checkedLeagues, unavailableLeagues),
            ownedLeagues,
            checkedLeagues,
            unavailableLeagues,
            ownedIn,
            availableIn,
            asOfUtc
        );

    /// <summary>
    /// Maps owned/checked/unavailable counts to an availability state. Uses the checked leagues as the
    /// denominator so a provider outage degrades one league without hiding the rest — but reserves
    /// <see cref="OwnershipAvailability.Owned"/> for the case where every configured league was
    /// verified (<paramref name="unavailableLeagues"/> is zero), so "Owned" never overstates.
    /// </summary>
    public static OwnershipAvailability Derive(
        int ownedLeagues,
        int checkedLeagues,
        int unavailableLeagues
    )
    {
        if (checkedLeagues <= 0)
            return OwnershipAvailability.Unknown;
        if (ownedLeagues <= 0)
            return OwnershipAvailability.Available;
        if (ownedLeagues >= checkedLeagues && unavailableLeagues == 0)
            return OwnershipAvailability.Owned;
        return OwnershipAvailability.AvailableInSome;
    }
}
