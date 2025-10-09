namespace FantasyFootball.Application.Players;

public interface IPlayersCatalog
{
    /// <summary>Ensures the on-disk cache is present and fresh enough (may contact Sleeper).</summary>
    Task WarmAsync(CancellationToken ct = default);

    /// <summary>Returns an immutable snapshot for lookups.</summary>
    Task<PlayersSnapshot> GetSnapshotAsync(CancellationToken ct = default);
}
