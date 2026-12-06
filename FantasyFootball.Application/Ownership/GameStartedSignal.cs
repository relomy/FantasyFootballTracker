namespace FantasyFootball.Application.Ownership;

/// <summary>Whether a player's NFL game this week has kicked off.</summary>
public enum GameStart
{
    /// <summary>No source could tell; never read as <see cref="NotStarted"/>.</summary>
    Unknown,
    NotStarted,
    Started,
}

/// <summary>
/// Provider-neutral "has this player's NFL game started" signal, keyed by canonical player id,
/// for the Sleeper game lock (#172). Every requested player gets an answer, Unknown when no
/// source could tell. Failures degrade to Unknown; cancellation propagates.
/// </summary>
public interface IGameStartedSignal
{
    Task<IReadOnlyDictionary<string, GameStart>> HasStartedAsync(
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct = default
    );
}

/// <summary>The signal with no source configured: every player is Unknown.</summary>
public sealed class NoGameStartedSignal : IGameStartedSignal
{
    public Task<IReadOnlyDictionary<string, GameStart>> HasStartedAsync(
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyDictionary<string, GameStart>>(
            playerIds
                .Distinct(StringComparer.Ordinal)
                .ToDictionary(id => id, _ => GameStart.Unknown)
        );
}
