namespace FantasyFootball.Infrastructure.Players;

/// <summary>
/// Canonical spellings of the NFL position and team codes the providers write differently, so
/// equivalent codes compare equal.
/// </summary>
internal static class NflCodes
{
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

    /// <summary>Every spelling that reads as this <see cref="NormalizeTeam"/> code, itself included.</summary>
    public static IEnumerable<string> TeamSpellings(string canonical) =>
        TeamAliases.Where(a => a.Value == canonical).Select(a => a.Key).Prepend(canonical);

    /// <summary>Every spelling of this <see cref="NormalizePositionClass"/> class, itself included.</summary>
    public static IEnumerable<string> PositionSpellings(string positionClass) =>
        positionClass == "DEF" ? ["DEF", "DST", "D/ST"] : [positionClass];

    /// <summary>
    /// Canonicalizes pro-team codes. ESPN and Sleeper share most codes; the known divergences are
    /// Washington (ESPN "WSH" vs Sleeper "WAS") and Jacksonville (FantasyPros "JAC" vs Sleeper
    /// "JAX"). Free-agent/no-team placeholders collapse to empty so they never register as a team
    /// change.
    /// </summary>
    public static string NormalizeTeam(string? team)
    {
        var t = (team ?? string.Empty).Trim().ToUpperInvariant();
        return TeamAliases.GetValueOrDefault(t, t);
    }
}
