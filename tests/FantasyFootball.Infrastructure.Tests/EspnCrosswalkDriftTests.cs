using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Infrastructure.Tests;

public sealed class EspnCrosswalkDriftTests
{
    [Fact]
    public void DstVsDef_IsNone_TheDefenseFalsePositive()
    {
        // ESPN labels team defenses "DST"; Sleeper stores "DEF". Same position class.
        var kind = EspnCrosswalkDrift.Classify(
            referencePosition: "DST",
            referenceTeam: "SF",
            sleeperPosition: "DEF",
            sleeperTeam: "SF"
        );

        Assert.Equal(DriftKind.None, kind);
    }

    [Fact]
    public void SamePositionSameTeam_IsNone()
    {
        var kind = EspnCrosswalkDrift.Classify("RB", "SF", "RB", "SF");
        Assert.Equal(DriftKind.None, kind);
    }

    [Fact]
    public void PositionClassChanged_IsHard()
    {
        var kind = EspnCrosswalkDrift.Classify("RB", "SF", "WR", "SF");
        Assert.Equal(DriftKind.Hard, kind);
    }

    [Fact]
    public void TeamOnlyChanged_IsSoft()
    {
        var kind = EspnCrosswalkDrift.Classify("RB", "SF", "RB", "KC");
        Assert.Equal(DriftKind.Soft, kind);
    }

    [Fact]
    public void MissingReferencePosition_IsNone_CannotTell()
    {
        // Id-only waiver references carry no position — "can't tell", never drift.
        var kind = EspnCrosswalkDrift.Classify(null, null, "RB", "SF");
        Assert.Equal(DriftKind.None, kind);
    }

    [Fact]
    public void PositionComparisonIsCaseInsensitive()
    {
        var kind = EspnCrosswalkDrift.Classify("rb", "sf", "RB", "SF");
        Assert.Equal(DriftKind.None, kind);
    }

    [Fact]
    public void TeamAlias_WshVsWas_SamePosition_IsNone()
    {
        // ESPN emits "WSH"; Sleeper stores "WAS". Canonicalized, same team.
        var kind = EspnCrosswalkDrift.Classify("QB", "WSH", "QB", "WAS");
        Assert.Equal(DriftKind.None, kind);
    }

    [Fact]
    public void MissingReferenceTeam_SamePosition_IsNone_CannotTellTeam()
    {
        // Position present and matching, team absent on the reference — no soft drift.
        var kind = EspnCrosswalkDrift.Classify("RB", null, "RB", "SF");
        Assert.Equal(DriftKind.None, kind);
    }

    [Fact]
    public void HardDriftWins_EvenWhenTeamAlsoDiffers()
    {
        var kind = EspnCrosswalkDrift.Classify("RB", "SF", "WR", "KC");
        Assert.Equal(DriftKind.Hard, kind);
    }
}
