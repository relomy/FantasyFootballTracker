using System.Text.Json.Serialization;
using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Application.Ownership;

/// <summary>
/// Whether a player is rostered across the configured leagues (GLOSSARY "Ownership headline").
/// It never says whether the player can be added; each league's Free agent or On waivers does.
/// </summary>
public enum OwnershipHeadline
{
    /// <summary>Ownership could not be determined for any configured league.</summary>
    Unknown,

    /// <summary>
    /// Owned in zero of the configured leagues we could check, including when every league that
    /// answered has No roster slot for the player.
    /// </summary>
    Unowned,

    /// <summary>Owned in some, but not verifiably all, of the configured leagues.</summary>
    OwnedInSome,

    /// <summary>Owned in every configured league, all of which were verified.</summary>
    Owned,
}

/// <summary>
/// A configured league where the player is rostered. The full owner workflow
/// (GET /api/players/{id}/ownership) remains the source for owner names. <see cref="TeamId"/>
/// lets the web match the league's Viewing-as team (docs/adr/0005 decision 5); null when unknown.
/// </summary>
public sealed record OwnedLeagueRef(
    string Provider,
    string LeagueId,
    string LeagueName,
    string? TeamName,
    string? TeamId
);

/// <summary>
/// A configured league where the player is not rostered and could be got: a Free agent there,
/// or On waivers with its <see cref="WaiverClearsAt"/> when known. Built only through
/// <see cref="FreeAgent"/> and <see cref="OnWaivers"/>, so no other League availability appears.
/// </summary>
public sealed record AvailableLeagueRef
{
    [JsonConstructor]
    private AvailableLeagueRef(
        string provider,
        string leagueId,
        string leagueName,
        LeagueAvailabilityState state,
        DateTimeOffset? waiverClearsAt
    )
    {
        Provider = provider;
        LeagueId = leagueId;
        LeagueName = leagueName;
        State = state;
        WaiverClearsAt = waiverClearsAt;
    }

    public static AvailableLeagueRef FreeAgent(
        string provider,
        string leagueId,
        string leagueName
    ) => new(provider, leagueId, leagueName, LeagueAvailabilityState.FreeAgent, null);

    public static AvailableLeagueRef OnWaivers(
        string provider,
        string leagueId,
        string leagueName,
        DateTimeOffset? clearsAt
    ) => new(provider, leagueId, leagueName, LeagueAvailabilityState.OnWaivers, clearsAt);

    public string Provider { get; }
    public string LeagueId { get; }
    public string LeagueName { get; }
    public LeagueAvailabilityState State { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? WaiverClearsAt { get; }
}

/// <summary>
/// The compact ownership summary attached to a trending player. The <see cref="Headline"/> is
/// derived from the configured leagues whose ownership we could actually check;
/// <see cref="UnavailableLeagues"/> surfaces how many were Unknown so a partial answer is honest
/// rather than hidden. Leagues with No roster slot for the player join neither count, but they
/// did answer, so they make the headline Unowned rather than Unknown.
/// <see cref="OwnedIn"/> names where the player is rostered; <see cref="AvailableIn"/> where they
/// are a Free agent or On waivers. <see cref="AsOfUtc"/> is the ownership
/// snapshot time, reported separately from the trending signal's own freshness.
/// </summary>
public sealed record OwnershipSummary(
    OwnershipHeadline Headline,
    int OwnedLeagues,
    int CheckedLeagues,
    int UnavailableLeagues,
    IReadOnlyList<OwnedLeagueRef> OwnedIn,
    IReadOnlyList<AvailableLeagueRef> AvailableIn,
    DateTimeOffset? AsOfUtc
)
{
    public static OwnershipSummary From(
        int ownedLeagues,
        int checkedLeagues,
        int unavailableLeagues,
        IReadOnlyList<OwnedLeagueRef> ownedIn,
        IReadOnlyList<AvailableLeagueRef> availableIn,
        DateTimeOffset? asOfUtc,
        int noRosterSlotLeagues
    ) =>
        new(
            Derive(ownedLeagues, checkedLeagues, unavailableLeagues, noRosterSlotLeagues),
            ownedLeagues,
            checkedLeagues,
            unavailableLeagues,
            ownedIn,
            availableIn,
            asOfUtc
        );

    /// <summary>
    /// Maps owned/checked/unavailable counts to an Ownership headline. Uses the checked leagues as the
    /// denominator so a provider outage degrades one league without hiding the rest — but reserves
    /// <see cref="OwnershipHeadline.Owned"/> for the case where every configured league was
    /// verified (<paramref name="unavailableLeagues"/> is zero), so "Owned" never overstates.
    /// A league with No roster slot (<paramref name="noRosterSlotLeagues"/>) is known not to roster
    /// the player, so it alone is enough for Unowned, though it never joins the denominator.
    /// </summary>
    public static OwnershipHeadline Derive(
        int ownedLeagues,
        int checkedLeagues,
        int unavailableLeagues,
        int noRosterSlotLeagues
    )
    {
        if (checkedLeagues + noRosterSlotLeagues <= 0)
            return OwnershipHeadline.Unknown;
        if (ownedLeagues <= 0)
            return OwnershipHeadline.Unowned;
        if (ownedLeagues >= checkedLeagues && unavailableLeagues == 0)
            return OwnershipHeadline.Owned;
        return OwnershipHeadline.OwnedInSome;
    }
}
