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

/// <summary>
/// Asks <paramref name="primary"/> first and <paramref name="fallback"/> only about the players the
/// primary left Unknown; a player neither can tell stays Unknown.
/// </summary>
public sealed class FallbackGameStartedSignal(
    IGameStartedSignal primary,
    IGameStartedSignal fallback
) : IGameStartedSignal
{
    public async Task<IReadOnlyDictionary<string, GameStart>> HasStartedAsync(
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct = default
    )
    {
        var first = await primary.HasStartedAsync(playerIds, ct).ConfigureAwait(false);
        var answers = playerIds
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(
                id => id,
                id => first.GetValueOrDefault(id, GameStart.Unknown),
                StringComparer.Ordinal
            );
        var undecided = answers
            .Where(a => a.Value == GameStart.Unknown)
            .Select(a => a.Key)
            .ToList();
        if (undecided.Count == 0)
            return answers;
        foreach (
            var (id, start) in await fallback.HasStartedAsync(undecided, ct).ConfigureAwait(false)
        )
        {
            if (answers.ContainsKey(id))
                answers[id] = start;
        }
        return answers;
    }
}
