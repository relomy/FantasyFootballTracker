using FantasyFootball.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Players;

public sealed class SleeperBackedPlayerIdCrosswalk : IPlayerIdCrosswalk
{
    private readonly SleeperPlayersCatalog _catalog;
    private readonly ILogger<SleeperBackedPlayerIdCrosswalk> _logger;

    public SleeperBackedPlayerIdCrosswalk(
        SleeperPlayersCatalog catalog,
        ILogger<SleeperBackedPlayerIdCrosswalk> logger
    )
    {
        _catalog = catalog;
        _logger = logger;
    }

    public string? MapEspnToInternal(string espnPlayerId)
    {
        if (string.IsNullOrWhiteSpace(espnPlayerId))
        {
            return null;
        }

        return _catalog.TryMapEspnToInternal(espnPlayerId, out var internalId) ? internalId : null;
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

            if (_catalog.TryMapEspnToInternal(raw, out var internalId))
            {
                result.Add(internalId);
            }
            else
            {
                _logger.LogInformation("no mapping for ESPN player id {EspnId}", raw);
            }
        }
        return result;
    }
}
