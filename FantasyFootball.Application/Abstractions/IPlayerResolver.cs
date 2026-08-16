namespace FantasyFootball.Application.Abstractions;

using FantasyFootball.Application.Dtos;

public interface IPlayerResolver
{
    /// Resolve a canonical internal player id to a full PlayerDto (from the catalog/snapshot).
    Task<PlayerDto?> ResolveByInternalId(string playerId, CancellationToken ct = default);

    /// Resolve by name with optional hints (position/team). Returns the best match with a confidence
    /// verdict (gating whether it may be persisted to the learned crosswalk), or null if none.
    Task<NameMatch?> ResolveByNameAndMeta(
        string fullName,
        string? position = null,
        string? nflTeam = null,
        CancellationToken ct = default
    );
}
