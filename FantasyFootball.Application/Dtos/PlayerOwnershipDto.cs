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
/// One league's ownership info (or free agent if team fields are null).
/// </summary>
public sealed record PlayerOwnershipEntryDto(
    string Provider, // "sleeper", "espn", ...
    string LeagueId,
    string? LeagueName, // optional: we try to fetch league name
    string? TeamId, // e.g., "r2" in Sleeper
    string? TeamName, // e.g., "Shadynasty's"
    string? OwnerName, // user display name, when available
    // True when the league had an unmapped remainder and the player was not found on any team: the
    // "not owned" result is not trustworthy because unresolvable references were dropped from the
    // roster. False for a genuine not-owned (fully mapped league) or when owned.
    bool DataIncomplete = false
)
{
    /// <summary>
    /// True only when a configured identity matches an owner identity token of the owning team.
    /// False in every other case (no team, another owner, or no identity configured). A false value
    /// renders <b>neutral</b> — never as an assertion that the team is "not yours". See docs/adr/0005.
    /// </summary>
    public bool OwnedByMe { get; init; }

    /// <summary>
    /// The owning team's owner identity token(s); empty for a free agent. Surfaced so future tooling
    /// can reason about ownership without re-deriving it (see the "owner identity token" glossary term).
    /// </summary>
    public IReadOnlyList<string> OwnerIdentityTokens { get; init; } = Array.Empty<string>();
}
