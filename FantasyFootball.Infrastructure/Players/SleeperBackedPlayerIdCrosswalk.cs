using System.Text.Json;
using FantasyFootball.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Players;

public sealed class SleeperBackedPlayerIdCrosswalk : IPlayerIdCrosswalk
{
    private readonly SleeperPlayersCatalog _catalog;
    private readonly ILogger<SleeperBackedPlayerIdCrosswalk> _logger;

    // Learned mappings are stored here (ESPN id -> internal id)
    private readonly string _sidecarPath;
    private readonly object _gate = new();
    private readonly Dictionary<string, string> _learned = new(StringComparer.Ordinal); // in-memory cache

    public SleeperBackedPlayerIdCrosswalk(
        SleeperPlayersCatalog catalog,
        IAppDataPathProvider paths,
        ILogger<SleeperBackedPlayerIdCrosswalk> logger
    )
    {
        _catalog = catalog;
        _logger = logger;

        var dir = Path.Combine(paths.GetDataDirectory(), "espn");
        Directory.CreateDirectory(dir);
        _sidecarPath = Path.Combine(dir, "espn-xwalk.json");

        LoadLearnedMappings();
    }

    // Best effort load of learned mappings
    private void LoadLearnedMappings()
    {
        try
        {
            if (!File.Exists(_sidecarPath))
            {
                return;
            }

            var json = File.ReadAllText(_sidecarPath);
            var disk = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            if (disk is null)
            {
                return;
            }

            foreach (var entry in disk)
            {
                _learned[entry.Key] = entry.Value;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to load learned ESPN crosswalk sidecar from {Path}",
                _sidecarPath
            );
        }
    }

    public string? MapEspnToInternal(string espnPlayerId)
    {
        if (string.IsNullOrWhiteSpace(espnPlayerId))
        {
            return null;
        }

        // 1) Catalog (authoritative, from Sleeper payload)
        if (_catalog.TryMapEspnToInternal(espnPlayerId, out var internalId))
        {
            return internalId;
        }

        // 2) Learned sidecar (things we’ve discovered by fallback resolution)
        lock (_gate)
        {
            return _learned.TryGetValue(espnPlayerId, out var learnedId) ? learnedId : null;
        }
    }

    public IReadOnlyList<string> MapEspnToInternal(IEnumerable<string> espnPlayerIds)
    {
        if (espnPlayerIds is null)
        {
            return Array.Empty<string>();
        }

        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var raw in espnPlayerIds)
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;

            var internalId = MapEspnToInternal(raw);
            if (internalId is null)
            {
                _logger.LogInformation("no mapping for ESPN player id {EspnId}", raw);
                continue;
            }

            // suppress duplicates of the same internal id within this batch
            if (seen.Add(internalId))
            {
                result.Add(internalId);
            }
            else
            {
                _logger.LogInformation(
                    "suppressing duplicate internal id '{InternalId}' for ESPN player id {EspnId}",
                    internalId,
                    raw
                );
            }
        }

        return result;
    }

    public string? MapInternalToEspn(string internalId) =>
        _catalog.TryMapInternalToEspn(internalId, out var espnId) ? espnId : null;

    public bool TryLearnEspnToInternal(string espnPlayerId, string internalId)
    {
        if (string.IsNullOrWhiteSpace(espnPlayerId) || string.IsNullOrWhiteSpace(internalId))
        {
            return false;
        }

        // If the catalog already knows a mapping, keep that as the source of truth.
        if (_catalog.TryMapEspnToInternal(espnPlayerId, out var catalogId))
        {
            if (!string.Equals(catalogId, internalId, StringComparison.Ordinal))
            {
                // We found a conflicting mapping — keep catalog's value.
                _logger.LogDebug(
                    "Refusing to overwrite catalog crosswalk for ESPN({EspnId}): catalog='{CatalogId}', learned='{LearnedId}'",
                    espnPlayerId,
                    catalogId,
                    internalId
                );
            }
            return false;
        }

        lock (_gate)
        {
            // If we already learned the same mapping, nothing to do.
            if (_learned.TryGetValue(espnPlayerId, out var existing))
            {
                if (string.Equals(existing, internalId, StringComparison.Ordinal))
                {
                    return false; // already learned
                }

                // Conflict with previously learned value — be conservative and keep first.
                _logger.LogDebug(
                    "Refusing to change learned crosswalk for ESPN({EspnId}) from '{Old}' to '{New}'",
                    espnPlayerId,
                    existing,
                    internalId
                );
                return false;
            }

            _learned[espnPlayerId] = internalId;

            // Persist sidecar (best effort)
            try
            {
                var json = JsonSerializer.Serialize(
                    _learned,
                    new JsonSerializerOptions { WriteIndented = true }
                );
                File.WriteAllText(_sidecarPath, json);
            }
            catch (Exception ex)
            {
                // Non-fatal: we still keep it in-memory
                _logger.LogWarning(
                    ex,
                    "Failed to persist learned ESPN crosswalk sidecar to {Path}",
                    _sidecarPath
                );
            }

            _logger.LogDebug(
                "learned crosswalk mapping ESPN({EspnId}) -> internal '{InternalId}'",
                espnPlayerId,
                internalId
            );
            return true;
        }
    }
}
