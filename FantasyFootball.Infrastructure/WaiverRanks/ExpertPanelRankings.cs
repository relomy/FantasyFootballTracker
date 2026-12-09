using FantasyFootball.Application.WaiverRanks;
using FantasyFootball.Infrastructure.Providers.Sleeper;

namespace FantasyFootball.Infrastructure.WaiverRanks;

/// <summary>
/// The cache and record of attempts of the Waiver ranks module. A panel's week is attempted at
/// most once per <see cref="RefreshAfter"/>: the attempt itself is kept, so concurrent callers
/// share it, a failure is replayed rather than retried, and a caller who cancels does not abandon
/// it. A position whose read failed answers with its last good copy, marked stale
/// (docs/adr/0006). Attempts and copies are kept per panel and week.
/// </summary>
internal sealed class ExpertPanelRankings(IEnumerable<IExpertPanelFeed> feeds, TimeProvider clock)
{
    public static readonly TimeSpan RefreshAfter = TimeSpan.FromHours(6);

    private readonly Dictionary<
        string,
        (Task<PositionRead[]> Reads, DateTimeOffset Until)
    > _attempts = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();

    /// <summary>The feed of <paramref name="panel"/>.</summary>
    /// <exception cref="ArgumentException">The module has none.</exception>
    public IExpertPanelFeed FeedFor(ExpertPanel panel) =>
        feeds.FirstOrDefault(f => f.Panel == panel)
        ?? throw new ArgumentException($"No Waiver ranks for the panel '{panel}'.", nameof(panel));

    /// <summary>One read per <see cref="WaiverPositions.All"/>, in that order.</summary>
    public Task<PositionRead[]> GetAsync(
        IExpertPanelFeed feed,
        SleeperSeasonWeek week,
        CancellationToken ct
    )
    {
        var key = $"{feed.Panel}:{week.Season}:{week.Week}";
        lock (_gate)
        {
            var known = _attempts.TryGetValue(key, out var attempt);
            if (!known || clock.GetUtcNow() >= attempt.Until)
            {
                var read = AttemptAsync(feed, known ? attempt.Reads : null, week);
                attempt = (read, clock.GetUtcNow() + RefreshAfter);
                _attempts[key] = attempt;
            }
            return attempt.Reads.WaitAsync(ct);
        }
    }

    private async Task<PositionRead[]> AttemptAsync(
        IExpertPanelFeed feed,
        Task<PositionRead[]>? previous,
        SleeperSeasonWeek week
    )
    {
        var lastGood = previous is null ? null : await previous.ConfigureAwait(false);
        var outcomes = await feed.ReadWeekAsync(week).ConfigureAwait(false);
        var fetchedAt = clock.GetUtcNow();
        return
        [
            .. WaiverPositions.All.Select(
                (position, i) => ReadOf(outcomes[position], lastGood?[i].Ranking, fetchedAt)
            ),
        ];
    }

    private static PositionRead ReadOf(
        PositionOutcome outcome,
        PositionRanking? lastGood,
        DateTimeOffset fetchedAt
    ) =>
        outcome switch
        {
            PositionOutcome.Ranked r => new PositionRead(
                new PositionRanking(fetchedAt, r.TotalRanked, r.Players),
                IsStale: false
            ),
            PositionOutcome.NotPublished => new PositionRead(
                new PositionRanking(fetchedAt, 0, []),
                IsStale: false
            ),
            _ => new PositionRead(lastGood, IsStale: lastGood is not null),
        };
}

/// <summary>
/// The latest attempt's answer for a position. <paramref name="Ranking"/> is null when it failed
/// with no good copy; <paramref name="IsStale"/> when it failed and this is an earlier one.
/// </summary>
internal sealed record PositionRead(PositionRanking? Ranking, bool IsStale)
{
    // An earlier copy that ranked nobody is old news: it says nothing about now.
    public WaiverRankingState State =>
        this switch
        {
            { Ranking.Players.Count: > 0 } => WaiverRankingState.Ready,
            { Ranking: not null, IsStale: false } => WaiverRankingState.NotPublished,
            _ => WaiverRankingState.Unavailable,
        };
}

internal sealed record PositionRanking(
    DateTimeOffset FetchedAtUtc,
    int TotalRanked,
    IReadOnlyList<RankedPlayer> Players
);
