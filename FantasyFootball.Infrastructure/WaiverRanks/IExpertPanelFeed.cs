using FantasyFootball.Application.WaiverRanks;
using FantasyFootball.Infrastructure.Providers.Sleeper;

namespace FantasyFootball.Infrastructure.WaiverRanks;

/// <summary>
/// One Expert panel's source of Waiver rankings, inside the Waiver ranks module (docs/adr/0006).
/// It reads the whole week and keeps the panel's own facts (keys, call limits, markup) to itself;
/// the module keeps the cache, the attempts, matching, availability and the states.
/// </summary>
internal interface IExpertPanelFeed
{
    ExpertPanel Panel { get; }

    /// <summary>False when the feed lacks what it needs to read; then it must not be called.</summary>
    bool IsConfigured { get; }

    /// <summary>
    /// The outcome of each of <see cref="WaiverPositions.All"/> for <paramref name="week"/>. A read
    /// that fails is <see cref="PositionOutcome.Unavailable"/>, never an exception.
    /// </summary>
    Task<IReadOnlyDictionary<string, PositionOutcome>> ReadWeekAsync(SleeperSeasonWeek week);
}

internal static class WaiverPositions
{
    public static readonly string[] All = ["QB", "RB", "WR", "TE", "DST"];
}

/// <summary>What a feed found for one position: a ranking, none yet, or a failed read.</summary>
internal abstract record PositionOutcome
{
    private PositionOutcome() { }

    /// <summary>
    /// The panel's ranking, in its order. <c>TotalRanked</c> can exceed the players sent. A ranking
    /// of nobody counts as not published.
    /// </summary>
    public sealed record Ranked(int TotalRanked, IReadOnlyList<RankedPlayer> Players)
        : PositionOutcome;

    /// <summary>The panel has no ranking for this week.</summary>
    public sealed record NotPublished : PositionOutcome;

    /// <summary>The read failed.</summary>
    public sealed record Unavailable : PositionOutcome;
}

/// <summary>
/// A player as an Expert panel ranks them, whatever the panel is. <c>PosRank</c> is the panel's
/// position number, e.g. "RB3". <c>PlayerPageUrl</c> is null when the panel has no page for them;
/// <c>Faab</c> when it has no suggested FAAB range for them.
/// </summary>
internal sealed record RankedPlayer(
    string Name,
    string Team,
    string Position,
    string PosRank,
    string? Note,
    string? PlayerPageUrl,
    string? SportradarId,
    FaabRangeDto? Faab = null
);
