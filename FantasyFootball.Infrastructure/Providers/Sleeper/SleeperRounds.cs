namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// Sleeper files each transaction under a round: the <c>leg</c> of the NFL state when it was
/// made. Every reader of rounds takes the current one from here, so they share cache keys.
/// </summary>
internal static class SleeperRounds
{
    /// <summary>The current round: the state's leg, else its week, never below 1.</summary>
    public static int Current(SleeperState? state) => Math.Max(1, state?.leg ?? state?.week ?? 1);
}
