using FantasyFootball.Application.Dtos;
using FantasyFootball.Infrastructure.Players;

namespace FantasyFootball.Infrastructure.Tests;

public sealed class MatchConfidencePolicyTests
{
    [Fact]
    public void ClearWinner_OverRunnerUp_IsHigh()
    {
        // A unique name match: the best candidate towers over the runner-up.
        var c = MatchConfidencePolicy.Evaluate(bestScore: 160, runnerUpScore: 40);
        Assert.Equal(MatchConfidence.High, c);
    }

    [Fact]
    public void ThinMarginOverRunnerUp_IsLow_TheSharedNameCase()
    {
        // Two players share a name; only meta boosts (team/pos) separate them. Not safe to persist.
        var c = MatchConfidencePolicy.Evaluate(bestScore: 108, runnerUpScore: 100);
        Assert.Equal(MatchConfidence.Low, c);
    }

    [Fact]
    public void SoleCandidate_IsHigh()
    {
        // No runner-up at all — unambiguous.
        var c = MatchConfidencePolicy.Evaluate(bestScore: 150, runnerUpScore: int.MinValue);
        Assert.Equal(MatchConfidence.High, c);
    }
}
