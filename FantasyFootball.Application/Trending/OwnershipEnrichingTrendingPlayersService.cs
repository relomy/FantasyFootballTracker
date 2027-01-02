using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.WaiverRanks;

namespace FantasyFootball.Application.Trending;

/// <summary>
/// Decorates the cached trending service, attaching each configured league's League availability to
/// each hydrated player. Ownership is read off the trending cache, and a failure to enrich never
/// removes the trending result — items simply keep a null (Unknown) ownership.
/// </summary>
public sealed class OwnershipEnrichingTrendingPlayersService(
    ITrendingPlayersService inner,
    ILeagueRosterSnapshots snapshots
) : ITrendingPlayersService
{
    private readonly ITrendingPlayersService _inner = inner;
    private readonly ILeagueRosterSnapshots _snapshots = snapshots;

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

        LeagueRosterSnapshot snapshot;
        try
        {
            snapshot = await _snapshots.CaptureAsync(players, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return dto; // enrichment must never hide the trending result
        }

        return dto with
        {
            Adds = Enrich(dto.Adds, snapshot),
            Drops = Enrich(dto.Drops, snapshot),
        };
    }

    private static TrendingSectionDto Enrich(
        TrendingSectionDto section,
        LeagueRosterSnapshot snapshot
    ) =>
        section with
        {
            Items = section
                .Items.Select(item =>
                    item with
                    {
                        Ownership = OwnershipOf(snapshot, item.Player.PlayerId),
                    }
                )
                .ToList(),
        };

    private static IReadOnlyList<TrendingLeagueDto> OwnershipOf(
        LeagueRosterSnapshot snapshot,
        string playerId
    ) =>
        [
            .. snapshot.Leagues.Select(league =>
                TrendingLeagueDto.For(
                    new LeagueRef(league.Provider, league.LeagueId, league.LeagueName),
                    league.AvailabilityOf(playerId)
                )
            ),
        ];
}
