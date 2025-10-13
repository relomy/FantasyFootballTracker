using FantasyFootball.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Players;

public sealed class SleeperBackedPlayerIdCrosswalk(
    SleeperPlayersCatalog catalog,
    ILogger<SleeperBackedPlayerIdCrosswalk> logger
) : IPlayerIdCrosswalk
{
    public string? MapEspnToInternal(string espnPlayerId)
    {
        if (string.IsNullOrWhiteSpace(espnPlayerId))
        {
            return null;
        }

        return catalog.TryMapEspnToInternal(espnPlayerId, out var internalId) ? internalId : null;
    }

    public IReadOnlyList<string> MapEspnToInternal(IEnumerable<string> espnPlayerIds)
    {
        if (espnPlayerIds is null)
        {
            return Array.Empty<string>();
        }

        var result = new List<string>();
        foreach (var raw in espnPlayerIds)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            if (catalog.TryMapEspnToInternal(raw, out var internalId))
            {
                result.Add(internalId);
            }
        }
        return result;
    }
}
