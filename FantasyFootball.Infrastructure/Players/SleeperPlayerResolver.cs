// FantasyFootball.Infrastructure/Players/SleeperPlayerResolver.cs
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Players;

public sealed class SleeperPlayerResolver(
    SleeperPlayersCatalog catalog,
    ILogger<SleeperPlayerResolver> logger
) : IPlayerResolver
{
    public PlayerDto? ResolveByInternalId(string playerId)
    {
        if (string.IsNullOrWhiteSpace(playerId))
        {
            return null;
        }

        // The catalog caches its snapshot; blocking here is safe in ASP.NET (no sync ctx).
        var snapshot = catalog.GetSnapshotAsync(default).GetAwaiter().GetResult();

        if (!snapshot.TryGet(playerId, out var lite))
        {
            return null;
        }

        return new PlayerDto(
            PlayerId: lite.PlayerId,
            FullName: lite.FullName,
            Position: lite.Position,
            NflTeam: lite.NflTeam
        );
    }
}
