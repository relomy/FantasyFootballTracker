using System.Net;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.WaiverRanks;
using FantasyFootball.Infrastructure.Players;
using FantasyFootball.Infrastructure.Providers.Sleeper;

namespace FantasyFootball.Infrastructure.Providers.FantasyPros;

/// <summary>
/// The Waiver ranks module: FantasyPros' ranking of each position for Sleeper's current week,
/// joined to canonical players (<see cref="FantasyProsPlayerMatcher"/>; an Unmatched player stays,
/// Unknown in every league), with each configured league's League availability. Only the rankings
/// are cached; matching and availability are done on every call.
/// </summary>
public sealed class FantasyProsWaiverRanks(
    SleeperLeagueReader sleeper,
    FantasyProsRankings rankings,
    SleeperPlayersCatalog catalog,
    ILeagueRosterSnapshots snapshots,
    IPlayerSearchRanker names,
    TimeProvider clock
) : IWaiverRanks
{
    private static readonly string[] Positions = ["QB", "RB", "WR", "TE", "DST"];

    public async Task<WaiverRanksDto> GetAsync(CancellationToken ct = default)
    {
        var week =
            await sleeper.GetRegularSeasonWeekAsync(ct).ConfigureAwait(false)
            ?? throw new ProviderUnavailableException("There is no regular-season week.");
        var fetched = await Task.WhenAll(Positions.Select(p => rankings.GetAsync(week, p, ct)))
            .ConfigureAwait(false);
        return WaiverRanksDto.Ready(
            week.Week,
            fetched.Min(r => r.FetchedAtUtc),
            await RankingsAsync(fetched, ct).ConfigureAwait(false)
        );
    }

    /// <summary>One ranking per entry of <see cref="Positions"/>, from one roster snapshot.</summary>
    private async Task<IReadOnlyList<WaiverRankingDto>> RankingsAsync(
        FantasyProsRanking[] fetched,
        CancellationToken ct
    )
    {
        // The Sportradar index is only filled once the catalog has loaded.
        var players = await catalog.GetSnapshotAsync(ct).ConfigureAwait(false);
        var matcher = new FantasyProsPlayerMatcher(catalog, players, names);
        var matches = fetched.Select(r => matcher.Match(r.Players)).ToArray();
        PlayerDetail[] matched =
        [
            .. matches
                .SelectMany(m => m)
                .Select(m => m.Player)
                .OfType<PlayerDetail>()
                .DistinctBy(p => p.PlayerId),
        ];
        var rosters = await snapshots
            .CaptureAsync([.. matched.Select(p => new PlayerPosition(p.PlayerId, p.Position))], ct)
            .ConfigureAwait(false);
        var summaries = OwnershipSummaryAggregator.Summarize(
            rosters,
            [.. matched.Select(p => p.PlayerId)],
            clock.GetUtcNow()
        );
        return
        [
            .. Positions.Select(
                (position, i) =>
                    new WaiverRankingDto(
                        position,
                        fetched[i].Count,
                        [.. matches[i].Select(m => EntryOf(m, rosters, summaries))]
                    )
            ),
        ];
    }

    private static WaiverRankEntryDto EntryOf(
        (FantasyProsPlayer Ranked, PlayerDetail? Player) match,
        LeagueRosterSnapshot rosters,
        IReadOnlyDictionary<string, OwnershipSummary> summaries
    )
    {
        var (ranked, player) = match;
        var note = WebUtility.HtmlDecode(ranked.Note); // the feed sends entities
        if (player is null)
            return WaiverRankEntryDto.UnmatchedPlayer(
                new UnmatchedPlayerDto(ranked.Name, ranked.PositionId, ranked.TeamId),
                ranked.PosRank,
                note,
                ranked.PlayerPageUrl,
                rosters.Leagues.Select(l => (l.Provider, l.LeagueId, l.LeagueName))
            );
        return WaiverRankEntryDto.Matched(
            player,
            ranked.PosRank,
            note,
            ranked.PlayerPageUrl,
            LeaguesOf(rosters, player.PlayerId),
            summaries[player.PlayerId].Headline
        );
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
