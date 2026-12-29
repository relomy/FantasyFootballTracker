using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Application.Players;

/// <summary>Why a defense rank could not be determined (GLOSSARY.md "Defense rank").</summary>
public enum DefenseRankReason
{
    ReadFailed,
    TeamUnmatched,
}

/// <summary>
/// This week's NFL opponent and its rank against the player's position, 1 to 32, with the fantasy
/// points a game it allows to that position and the average across defenses. Either number is null
/// when the provider does not give it.
/// </summary>
public sealed record OpponentDefense(
    string Opponent,
    int Rank,
    double? PointsAllowed = null,
    double? AveragePointsAllowed = null
);

/// <summary>
/// This week's NFL opponents and their ranks by position (GLOSSARY.md "Defense rank"). The maps are
/// keyed by team code, then position, and must compare both ignoring case. A listed team with no
/// positions is on a bye; a position it does not list is one the provider does not rank.
/// </summary>
public sealed class DefenseRanks
{
    private readonly IReadOnlyDictionary<
        string,
        IReadOnlyDictionary<string, OpponentDefense>
    >? _byTeam;
    private readonly bool _offered;

    public DefenseRanks(
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, OpponentDefense>> byTeam
    )
    {
        _byTeam = byTeam;
        _offered = true;
    }

    private DefenseRanks(bool offered) => _offered = offered;

    /// <summary>There are no ranks to show: the provider has none, or there is no NFL week.</summary>
    public static DefenseRanks NotOffered { get; } = new(offered: false);

    /// <summary>The read failed: every answer is unknown (read failed).</summary>
    public static DefenseRanks Failed { get; } = new(offered: true);

    /// <summary>
    /// The opponent of <paramref name="nflTeam"/> and its rank against <paramref name="position"/>:
    /// known (null for a bye, no team or an unranked position) or unknown with a reason. Null when
    /// ranks are <see cref="NotOffered"/>.
    /// </summary>
    public Checked<OpponentDefense?, DefenseRankReason>? Against(string? nflTeam, string? position)
    {
        if (!_offered)
            return null;
        if (_byTeam is null)
            return Unknown(DefenseRankReason.ReadFailed);
        // "FA" is the catalog's stand-in for no team.
        if (
            string.IsNullOrWhiteSpace(nflTeam)
            || nflTeam.Equals("FA", StringComparison.OrdinalIgnoreCase)
        )
            return Known(null);
        return _byTeam.TryGetValue(nflTeam, out var byPosition)
            ? Known(byPosition.GetValueOrDefault(position ?? string.Empty))
            : Unknown(DefenseRankReason.TeamUnmatched);
    }

    private static Checked<OpponentDefense?, DefenseRankReason> Known(OpponentDefense? value) =>
        Checked<OpponentDefense?, DefenseRankReason>.Of(value);

    private static Checked<OpponentDefense?, DefenseRankReason> Unknown(DefenseRankReason reason) =>
        Checked<OpponentDefense?, DefenseRankReason>.Unknown(reason);
}
