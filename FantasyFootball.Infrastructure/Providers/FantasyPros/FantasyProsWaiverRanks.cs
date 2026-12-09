using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.WaiverRanks;
using FantasyFootball.Infrastructure.Players;
using FantasyFootball.Infrastructure.Providers.Sleeper;

namespace FantasyFootball.Infrastructure.Providers.FantasyPros;

/// <summary>
/// The Waiver ranks module: FantasyPros' ranking for Sleeper's current week, joined to canonical
/// players by Sportradar id (a player with no match is left out), with each configured league's
/// League availability. Only the ranking is cached; availability is read on every call.
/// </summary>
public sealed class FantasyProsWaiverRanks(
    SleeperLeagueReader sleeper,
    FantasyProsRankings rankings,
    SleeperPlayersCatalog catalog,
    ILeagueRosterSnapshots snapshots,
    TimeProvider clock
) : IWaiverRanks
{
    private const string Position = "RB";

    public async Task<WaiverRanksDto> GetAsync(CancellationToken ct = default)
    {
        var week =
            await sleeper.GetRegularSeasonWeekAsync(ct).ConfigureAwait(false)
            ?? throw new ProviderUnavailableException("There is no regular-season week.");
        var ranking = await rankings.GetAsync(week, Position, ct).ConfigureAwait(false);
        var entries = await EntriesAsync(ranking, ct).ConfigureAwait(false);
        return WaiverRanksDto.Ready(
            week.Week,
            ranking.FetchedAtUtc,
            [new WaiverRankingDto(Position, entries)]
        );
    }

    private async Task<IReadOnlyList<WaiverRankEntryDto>> EntriesAsync(
        FantasyProsRanking ranking,
        CancellationToken ct
    )
    {
        var matched = await MatchAsync(ranking, ct).ConfigureAwait(false);
        var rosters = await snapshots
            .CaptureAsync(
                [.. matched.Select(m => new PlayerPosition(m.Player.PlayerId, m.Player.Position))],
                ct
            )
            .ConfigureAwait(false);
        var summaries = OwnershipSummaryAggregator.Summarize(
            rosters,
            [.. matched.Select(m => m.Player.PlayerId)],
            clock.GetUtcNow()
        );
        return
        [
            .. matched.Select(m => new WaiverRankEntryDto(
                m.Player,
                m.Ranked.PosRank,
                m.Ranked.Note,
                m.Ranked.PlayerPageUrl,
                LeaguesOf(rosters, m.Player.PlayerId),
                summaries[m.Player.PlayerId].Headline
            )),
        ];
    }

    private async Task<List<(FantasyProsPlayer Ranked, PlayerDetail Player)>> MatchAsync(
        FantasyProsRanking ranking,
        CancellationToken ct
    )
    {
        // The Sportradar index is only filled once the catalog has loaded.
        var players = await catalog.GetSnapshotAsync(ct).ConfigureAwait(false);
        var matched = new List<(FantasyProsPlayer, PlayerDetail)>();
        foreach (var ranked in ranking.Players)
        {
            if (
                catalog.TryMapSportradarToInternal(ranked.SportsdataId ?? "", out var id)
                && players.TryGetDetail(id, out var player)
            )
                matched.Add((ranked, player));
        }
        return matched;
    }

    private static IReadOnlyList<WaiverRankLeagueDto> LeaguesOf(
        LeagueRosterSnapshot rosters,
        string playerId
    ) =>
        [
            .. rosters.Leagues.Select(league => new WaiverRankLeagueDto(
                league.Provider,
                league.LeagueId,
                league.LeagueName,
                LeagueAvailabilityDto.From(league.AvailabilityOf(playerId))
            )),
        ];
}
