namespace FantasyFootball.Application.Players;

public interface IPlayersCatalog
{
    /// <summary>Ensures the on-disk cache is present and fresh enough (may contact Sleeper).</summary>
    Task WarmAsync(CancellationToken ct = default);

    /// <summary>Returns an immutable snapshot for lookups.</summary>
    Task<PlayersSnapshot> GetSnapshotAsync(CancellationToken ct = default);

    /// <summary>Returns full detail for a single player by id, or null if unknown.</summary>
    Task<PlayerDetail?> GetPlayerAsync(string playerId, CancellationToken ct = default);

    /// <summary>Returns current catalog status (etag, timestamp, count).</summary>
    Task<PlayersCatalogStatus> GetStatusAsync(CancellationToken ct = default);

    /// <summary>Searches players by full or partial name match.</summary>
    Task<IReadOnlyList<PlayerLite>> SearchByNameAsync(
        string query,
        int limit = 10,
        CancellationToken ct = default
    );
}
