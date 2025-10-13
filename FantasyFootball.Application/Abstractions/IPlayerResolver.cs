namespace FantasyFootball.Application.Abstractions;

using FantasyFootball.Application.Dtos;

public interface IPlayerResolver
{
    /// Resolve a canonical internal player id to a full PlayerDto (from the catalog/snapshot).
    PlayerDto? ResolveByInternalId(string playerId);
}
