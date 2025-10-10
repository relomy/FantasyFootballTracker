using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Application.Abstractions;

public interface IPlayerOwnershipService
{
    /// <summary>
    /// Finds where a given player is rostered across all configured leagues / providers.
    /// </summary>
    Task<PlayerOwnershipDto> GetOwnershipAsync(string playerId, CancellationToken ct = default);
}
