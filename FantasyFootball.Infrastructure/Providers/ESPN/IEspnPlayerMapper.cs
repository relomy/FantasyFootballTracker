using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// What ESPN gives us for a player at a call site. Always carries an ESPN player id; on rosters it
/// also carries name/position/pro team, but on waiver transactions it carries the id alone. The
/// mapper's real gate is "is a name present?", not which call site produced the reference.
/// </summary>
public sealed record EspnPlayerRef(
    string EspnId,
    string? Name = null,
    string? Position = null,
    string? ProTeam = null
);

/// <summary>
/// Which arm of the mapping protocol produced the outcome for a single player. Exactly one per
/// player.
/// </summary>
public enum EspnMappingOutcome
{
    /// <summary>Crosswalk hit that resolved cleanly to player detail.</summary>
    CrosswalkHit,

    /// <summary>Name fallback found a match (crosswalk missed, or hit but resolved stale).</summary>
    FallbackHit,

    /// <summary>Name fallback was attempted (a name was present) but found nothing.</summary>
    FallbackMiss,

    /// <summary>No mapping and no name to fall back on — the protocol could not even try.</summary>
    Unmapped,
}

/// <summary>
/// The result of mapping one ESPN player reference to an internal player.
/// </summary>
/// <param name="Player">The resolved player, or null when unmapped.</param>
/// <param name="Outcome">Which arm of the protocol produced this result.</param>
/// <param name="Learned">
/// True when this call newly learned the mapping back into the crosswalk (only possible on
/// <see cref="EspnMappingOutcome.FallbackHit"/>).
/// </param>
public sealed record EspnMapping(
    PlayerDto? Player,
    EspnMappingOutcome Outcome,
    bool Learned = false
);

/// <summary>
/// Owns the whole ESPN player-mapping protocol behind one method: crosswalk the ESPN id → resolve
/// the internal id to detail → (when a name is present) fall back to name matching → learn the
/// discovered mapping back. Both ESPN providers call this instead of carrying the protocol
/// themselves. Delegates the individual steps to <see cref="Application.Abstractions.IPlayerIdCrosswalk"/>
/// and <see cref="Application.Abstractions.IPlayerResolver"/>; it orchestrates, it does not
/// re-implement them.
/// </summary>
public interface IEspnPlayerMapper
{
    Task<EspnMapping> Map(EspnPlayerRef reference, CancellationToken ct = default);
}
