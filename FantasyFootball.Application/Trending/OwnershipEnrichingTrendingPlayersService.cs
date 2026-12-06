using FantasyFootball.Application.Ownership;

namespace FantasyFootball.Application.Trending;

/// <summary>
/// Decorates the cached trending service, attaching a cross-league ownership summary to each hydrated
/// player. Ownership is computed off the trending cache so its freshness (<see
/// cref="OwnershipSummary.AsOfUtc"/>) stays distinct from the Sleeper signal's freshness, and a
/// failure to enrich never removes the trending result — items simply keep a null (Unknown) summary.
/// </summary>
public sealed class OwnershipEnrichingTrendingPlayersService(
    ITrendingPlayersService inner,
    ILeagueRosterSnapshots snapshots,
    ITrendingClock clock
) : ITrendingPlayersService
{
    private readonly ITrendingPlayersService _inner = inner;
    private readonly ILeagueRosterSnapshots _snapshots = snapshots;
    private readonly ITrendingClock _clock = clock;

    public async Task<TrendingPlayersDto> GetAsync(
        TrendingQuery query,
        CancellationToken ct = default
    )
    {
        var dto = await _inner.GetAsync(query, ct);

        var players = dto
            .Adds.Items.Concat(dto.Drops.Items)
            .Select(item => new PlayerPosition(item.Player.PlayerId, item.Player.Position))
            .DistinctBy(player => player.PlayerId, StringComparer.Ordinal)
            .ToArray();

        if (players.Length == 0)
            return dto;

        IReadOnlyDictionary<string, OwnershipSummary> summaries;
        try
        {
            var snapshot = await _snapshots.CaptureAsync(players, ct);
            summaries = OwnershipSummaryAggregator.Summarize(
                snapshot,
                players.Select(player => player.PlayerId).ToArray(),
                _clock.Now
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return dto; // enrichment must never hide the trending result
        }

        return dto with
        {
            Adds = Enrich(dto.Adds, summaries),
            Drops = Enrich(dto.Drops, summaries),
        };
    }

    private static TrendingSectionDto Enrich(
        TrendingSectionDto section,
        IReadOnlyDictionary<string, OwnershipSummary> summaries
    ) =>
        section with
        {
            Items = section
                .Items.Select(item =>
                    summaries.TryGetValue(item.Player.PlayerId, out var summary)
                        ? item with
                        {
                            Ownership = summary,
                        }
                        : item
                )
                .ToList(),
        };
}
