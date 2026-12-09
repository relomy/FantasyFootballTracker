namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// Classification of metadata drift between an ESPN player reference and the resolved Sleeper detail.
/// </summary>
public enum DriftKind
{
    /// <summary>No meaningful drift — matching position class (and team, when comparable), or the
    /// reference carries no position to compare ("can't tell").</summary>
    None,

    /// <summary>Team-only change. Log, never act (free agents, byes, mid-week trades make this noisy).</summary>
    Soft,

    /// <summary>The normalized position <em>class</em> changed. The trustworthy "this hit may be wrong" signal.</summary>
    Hard,
}

/// <summary>
/// Normalizes the crosswalk drift signal before comparison so it means something. Raw string equality
/// on position/team is untrustworthy: ESPN labels team defenses "DST" while Sleeper stores "DEF", so
/// every defense would otherwise log a false mismatch, and pro-team codes diverge (e.g. WSH vs WAS).
/// Detection only — no behavior change lives here. See docs/adr/0002-espn-crosswalk-metadata-drift.md.
/// </summary>
public static class EspnCrosswalkDrift
{
    /// <summary>
    /// Classifies drift by position <em>class</em> first, then team. A missing reference position is
    /// never drift (id-only waiver references carry none). Hard drift wins over soft.
    /// </summary>
    public static DriftKind Classify(
        string? referencePosition,
        string? referenceTeam,
        string sleeperPosition,
        string sleeperTeam
    )
    {
        // Missing reference position => "can't tell", never drift.
        if (string.IsNullOrWhiteSpace(referencePosition))
        {
            return DriftKind.None;
        }

        if (
            !string.Equals(
                NormalizePositionClass(referencePosition),
                NormalizePositionClass(sleeperPosition),
                StringComparison.Ordinal
            )
        )
        {
            return DriftKind.Hard;
        }

        // Position class matches. A missing reference team can't be soft drift ("can't tell").
        if (string.IsNullOrWhiteSpace(referenceTeam))
        {
            return DriftKind.None;
        }

        return string.Equals(
            NormalizeTeam(referenceTeam),
            NormalizeTeam(sleeperTeam),
            StringComparison.Ordinal
        )
            ? DriftKind.None
            : DriftKind.Soft;
    }

    /// <summary>
    /// Collapses known-equivalent position classes to a single canonical token. ESPN's DST (positionId
    /// 16) and Sleeper's DEF are the same class. QB/RB/WR/TE/K and the IDP classes (DL/LB/DB) share
    /// vocabulary across both providers, so they canonicalize to themselves.
    /// </summary>
    public static string NormalizePositionClass(string? position)
    {
        var p = (position ?? string.Empty).Trim().ToUpperInvariant();
        return p switch
        {
            "DST" or "DEF" or "D/ST" => "DEF",
            _ => p,
        };
    }

    // Spellings that are not Sleeper's; the no-team placeholders read as no team.
    private static readonly Dictionary<string, string> TeamAliases = new(StringComparer.Ordinal)
    {
        ["FA"] = string.Empty,
        ["RET"] = string.Empty,
        ["NONE"] = string.Empty,
        ["WSH"] = "WAS",
        ["JAC"] = "JAX",
    };

    /// <summary>
    /// Canonicalizes pro-team codes so equivalent codes compare equal. ESPN and Sleeper share most
    /// codes; the known divergences are Washington (ESPN "WSH" vs Sleeper "WAS") and Jacksonville
    /// (FantasyPros "JAC" vs Sleeper "JAX"). Free-agent/no-team placeholders collapse to empty so
    /// they never register as a team change.
    /// </summary>
    public static string NormalizeTeam(string? team)
    {
        var t = (team ?? string.Empty).Trim().ToUpperInvariant();
        return TeamAliases.GetValueOrDefault(t, t);
    }
}
