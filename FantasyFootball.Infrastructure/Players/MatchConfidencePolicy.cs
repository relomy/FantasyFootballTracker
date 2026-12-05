using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Infrastructure.Players;

/// <summary>
/// Decides whether a name-fallback match is trustworthy enough to persist to the learned crosswalk.
/// The dangerous case (#21) is two players sharing a name: the ranker separates them only by meta
/// boosts (team/pos), so the winning margin over the runner-up is small. A genuine unique match wins
/// by a large margin (near-exact name equality dominates the score). Requiring a clear margin keeps
/// ambiguous guesses out of the sidecar while still serving them for the immediate request.
/// </summary>
public static class MatchConfidencePolicy
{
    /// <summary>
    /// Minimum lead over the runner-up to call a match unambiguous. Meta boosts alone
    /// (<see cref="SleeperPlayerResolver.TeamMatchBoost"/> +
    /// <see cref="SleeperPlayerResolver.PositionMatchBoost"/>) cannot clear this, so a match
    /// separated only by metadata is treated as Low.
    /// </summary>
    public const int MinMargin = 20;

    /// <summary>
    /// Evaluates confidence from the best candidate's score and the runner-up's score. Pass
    /// <see cref="int.MinValue"/> for <paramref name="runnerUpScore"/> when there is no runner-up.
    /// </summary>
    public static MatchConfidence Evaluate(int bestScore, int runnerUpScore)
    {
        if (runnerUpScore == int.MinValue)
        {
            return MatchConfidence.High;
        }

        return bestScore - runnerUpScore >= MinMargin ? MatchConfidence.High : MatchConfidence.Low;
    }
}
