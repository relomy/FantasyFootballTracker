using System.Text.Json.Serialization;
using FantasyFootball.Application.Ownership;

namespace FantasyFootball.Application.Dtos;

/// <summary>
/// Aggregated ownership information for a single player across many leagues/providers.
/// </summary>
public sealed record PlayerOwnershipDto(
    string PlayerId,
    string FullName,
    IReadOnlyList<PlayerOwnershipEntryDto> Ownerships
);

/// <summary>
/// One league's ownership info. <see cref="LeagueAvailability"/> is the verdict; the team fields are
/// set only when it is Owned.
/// </summary>
public sealed record PlayerOwnershipEntryDto(
    string Provider, // "sleeper", "espn", ...
    string LeagueId,
    string? LeagueName, // optional: we try to fetch league name
    string? TeamId, // e.g., "r2" in Sleeper
    string? TeamName, // e.g., "Shamrock's"
    string? OwnerName, // user display name, when available
    LeagueAvailabilityDto LeagueAvailability
)
{
    /// <summary>
    /// True only when a configured identity matches an owner identity token of the owning team.
    /// False in every other case (no team, another owner, or no identity configured). A false value
    /// renders <b>neutral</b> — never as an assertion that the team is "not yours". See docs/adr/0005.
    /// </summary>
    public bool OwnedByMe { get; init; }

    /// <summary>
    /// The owning team's owner identity token(s); empty unless Owned. Surfaced so future tooling
    /// can reason about ownership without re-deriving it (see the "owner identity token" glossary term).
    /// </summary>
    public IReadOnlyList<string> OwnerIdentityTokens { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Where the player sits on the owning team's roster, read from the roster snapshot (no extra
    /// provider call). <see cref="RosterSlot.Unknown"/> unless Owned and the provider could tell.
    /// </summary>
    public RosterSlot Slot { get; init; }
}

/// <summary>
/// The wire form of a <see cref="Ownership.LeagueAvailability"/> verdict (GLOSSARY "League
/// availability"). <see cref="Reason"/> is sent only when Unknown, and <see cref="WaiverClearsAt"/>
/// only when On waivers with a known clear time.
/// </summary>
public sealed record LeagueAvailabilityDto
{
    [JsonConstructor]
    private LeagueAvailabilityDto(
        LeagueAvailabilityState state,
        LeagueAvailability.UnknownReason? reason,
        DateTimeOffset? waiverClearsAt
    )
    {
        State = state;
        Reason = reason;
        WaiverClearsAt = waiverClearsAt;
    }

    public static LeagueAvailabilityDto Owned { get; } =
        new(LeagueAvailabilityState.Owned, null, null);

    public static LeagueAvailabilityDto FreeAgent { get; } =
        new(LeagueAvailabilityState.FreeAgent, null, null);

    public static LeagueAvailabilityDto NoRosterSlot { get; } =
        new(LeagueAvailabilityState.NoRosterSlot, null, null);

    public static LeagueAvailabilityDto OnWaivers(DateTimeOffset? clearsAt) =>
        new(LeagueAvailabilityState.OnWaivers, null, clearsAt);

    public static LeagueAvailabilityDto Unknown(LeagueAvailability.UnknownReason reason) =>
        new(LeagueAvailabilityState.Unknown, reason, null);

    /// <summary>The wire form of <paramref name="verdict"/>; an owning team is not carried.</summary>
    public static LeagueAvailabilityDto From(LeagueAvailability verdict) =>
        verdict switch
        {
            LeagueAvailability.Owned => Owned,
            LeagueAvailability.FreeAgent => FreeAgent,
            LeagueAvailability.OnWaivers { ClearsAt: var clearsAt } => OnWaivers(clearsAt),
            LeagueAvailability.Unknown { Reason: var reason } => Unknown(reason),
            LeagueAvailability.NoRosterSlot => NoRosterSlot,
            // A new verdict must be projected on purpose, never skipped silently.
            _ => throw new System.Diagnostics.UnreachableException(),
        };

    public LeagueAvailabilityState State { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LeagueAvailability.UnknownReason? Reason { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? WaiverClearsAt { get; }
}

public enum LeagueAvailabilityState
{
    Owned,
    FreeAgent,
    OnWaivers,
    Unknown,
    NoRosterSlot,
}
