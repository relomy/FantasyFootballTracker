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

    /// <summary>The roster is complete and the player is not on it.</summary>
    public sealed record Free : LeagueAvailability;

    /// <summary>The league's ownership cannot be determined, for <paramref name="Reason"/>.</summary>
    public sealed record Unknown(UnknownReason Reason) : LeagueAvailability;

    public enum UnknownReason
    {
        /// <summary>The roster fetch failed (GLOSSARY "Unavailable league").</summary>
        UnavailableLeague,

        /// <summary>The roster has an unmapped remainder (GLOSSARY "Incomplete roster").</summary>
        IncompleteRoster,
    }
}
