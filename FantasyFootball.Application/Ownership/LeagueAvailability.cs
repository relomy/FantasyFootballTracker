using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Application.Ownership;

/// <summary>
/// One player's ownership verdict in one configured league (GLOSSARY "League availability").
/// Identity-agnostic: Owned carries the owning team, never Owned-by-me.
/// </summary>
public abstract record LeagueAvailability
{
    private LeagueAvailability() { }

    /// <summary>The player is on <paramref name="Team"/>'s roster.</summary>
    public sealed record Owned(TeamWithPlayersDto Team) : LeagueAvailability;

    /// <summary>The roster is complete, the player is not on it, and can be added right now.</summary>
    public sealed record FreeAgent : LeagueAvailability;

    /// <summary>
    /// The roster is complete and the player is not on it, but can only be claimed until
    /// <paramref name="ClearsAt"/> (GLOSSARY "Waiver clear time"), when known.
    /// </summary>
    public sealed record OnWaivers(DateTimeOffset? ClearsAt) : LeagueAvailability;

    /// <summary>The league's ownership cannot be determined, for <paramref name="Reason"/>.</summary>
    public sealed record Unknown(UnknownReason Reason) : LeagueAvailability;

    /// <summary>The league's lineup does not use the player's position (GLOSSARY "No roster slot").</summary>
    public sealed record NoRosterSlot : LeagueAvailability;

    public enum UnknownReason
    {
        /// <summary>The roster fetch failed (GLOSSARY "Unavailable league").</summary>
        UnavailableLeague,

        /// <summary>The roster has an unmapped remainder (GLOSSARY "Incomplete roster").</summary>
        IncompleteRoster,

        /// <summary>Free agent or On waivers could not be told (GLOSSARY "Waiver status unavailable").</summary>
        WaiverStatusUnavailable,

        /// <summary>A ranked player has no canonical player to look up (GLOSSARY "Unmatched player").</summary>
        UnmatchedPlayer,
    }
}
