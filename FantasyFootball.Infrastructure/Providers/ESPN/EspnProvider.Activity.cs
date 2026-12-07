using System.Globalization;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Infrastructure.Caching;

namespace FantasyFootball.Infrastructure.Providers.Espn;

// Recent activity (GLOSSARY "Activity entry"): one entry per ESPN mTransactions2 transaction.
public sealed partial class EspnProvider
{
    private static readonly StringComparer Ci = StringComparer.OrdinalIgnoreCase;

    /// <summary>
    /// The league's Recent activity for the current scoring period and the ones before it, newest
    /// first. "This week plus last" is ESPN's own <c>scoringPeriodId</c>, counted back from the
    /// league status' latest period and never below its first, so it follows ESPN's numbering
    /// where Sleeper follows its state's leg. A failed read throws (docs/adr/0004), and a feed is
    /// kept briefly in <see cref="EspnActivityCache"/>, a failed read too, so a down ESPN is asked
    /// again only after <see cref="EspnActivityCache.FailureFor"/>. A read the caller cancelled is
    /// never remembered.
    /// </summary>
    public Task<IReadOnlyList<ActivityEntryDto>> GetActivityAsync(
        string leagueId,
        int weeks = 2,
        CancellationToken ct = default
    ) =>
        activityCache.Feeds.GetOrLoadAsync(
            $"{_opts.Season}:{leagueId}:{weeks}",
            () => LoadActivityAsync(leagueId, weeks, ct),
            _ => EspnActivityCache.EntriesFor,
            EspnActivityCache.FailureFor,
            ReadTimeout.Remember(ct)
        );

    private async Task<IReadOnlyList<ActivityEntryDto>> LoadActivityAsync(
        string leagueId,
        int weeks,
        CancellationToken ct
    )
    {
        var txns = await ReadTransactionsAsync(
                leagueId,
                () => ReadActivityWindowAsync(leagueId, weeks, ct),
                ct
            )
            .ConfigureAwait(false);
        var site = await FetchLeagueWebsiteSafeAsync(leagueId, ct).ConfigureAwait(false);
        var teamMeta = BuildTeamMetaLookup(site);

        var entries = new List<ActivityEntryDto>();
        foreach (var t in txns)
        {
            if (await BuildActivityEntryAsync(t, teamMeta, ct).ConfigureAwait(false) is { } entry)
                entries.Add(entry);
        }

        return entries
            .OrderByDescending(e => e.At)
            .ThenBy(e => e.Id, StringComparer.Ordinal)
            .ToList();
    }

    private async Task<List<EspnTransaction>> ReadActivityWindowAsync(
        string leagueId,
        int weeks,
        CancellationToken ct
    )
    {
        var league = await client.GetLeagueAsync(_opts.Season, leagueId, ct).ConfigureAwait(false);
        var first = league?.Status?.FirstScoringPeriod ?? 1;
        var latest = Math.Max(first, league?.Status?.LatestScoringPeriod ?? first);
        var periods = Enumerable
            .Range(0, Math.Max(1, weeks))
            .Select(i => latest - i)
            .Where(p => p >= first);
        return await ReadPeriodsAsync(leagueId, periods, ct).ConfigureAwait(false);
    }

    private async Task<ActivityEntryDto?> BuildActivityEntryAsync(
        EspnTransaction t,
        Dictionary<int, EspnTeamMeta> teamMeta,
        CancellationToken ct
    )
    {
        if (
            ActivityTypeOf(t) is not string type
            || ActivityStatusOf(t) is not string status
            || (t.ProcessDateMs ?? t.ProposedDateMs) is not long at
        )
            return null;

        var moves = await ActivityMovesAsync(t, teamMeta, ct).ConfigureAwait(false);
        if (moves.Count == 0)
            return null;

        decimal? bid = null;
        if (type == ActivityTypes.WaiverClaim && t.BidAmount is int amount)
            bid = Convert.ToDecimal(amount);
        return new ActivityEntryDto(
            t.Id,
            DateTimeOffset.FromUnixTimeMilliseconds(at),
            type,
            status,
            moves,
            bid
        );
    }

    // A free-agent transaction with no add is a drop. A ROSTER transaction is a lineup move
    // unless it only drops, which is a real drop.
    private static string? ActivityTypeOf(EspnTransaction t)
    {
        var items = t.Items ?? [];
        var adds = items.Any(i => Ci.Equals(i.Type, "ADD"));
        var drops = items.Any(i => Ci.Equals(i.Type, "DROP"));
        if (Ci.Equals(t.Type, "WAIVER"))
            return ActivityTypes.WaiverClaim;
        if (Ci.Equals(t.Type, "FREEAGENT"))
            return adds ? ActivityTypes.FreeAgentAdd : ActivityTypes.Drop;
        if (IsAcceptedTrade(t))
            return ActivityTypes.Trade;
        return Ci.Equals(t.Type, "ROSTER") && drops && !adds ? ActivityTypes.Drop : null;
    }

    // ESPN's accepted-trade type name is unconfirmed: the live league has had no accepted trade
    // (only cancelled TRADE_PROPOSAL). TRADE_ACCEPT and TRADE_UPHOLD (the league review's
    // approval) are the names ESPN's clients use, so both are taken. A proposal, decline or veto
    // never moved a player.
    private static bool IsAcceptedTrade(EspnTransaction t) =>
        Ci.Equals(t.Type, "TRADE_ACCEPT") || Ci.Equals(t.Type, "TRADE_UPHOLD");

    // EXECUTED is complete. A failed or cancelled transaction never happened, so it is left out.
    // Anything else, PENDING and unknown states alike, is pending as NormalizeStatus reads it.
    private static string? ActivityStatusOf(EspnTransaction t)
    {
        if (Ci.Equals(t.Status, "EXECUTED"))
            return ActivityStatuses.Complete;
        if (
            t.Status.StartsWith("FAILED_", StringComparison.OrdinalIgnoreCase)
            || t.Status.StartsWith("CANCEL", StringComparison.OrdinalIgnoreCase)
        )
            return null;
        return ActivityStatuses.Pending;
    }

    private async Task<List<ActivityMoveDto>> ActivityMovesAsync(
        EspnTransaction t,
        Dictionary<int, EspnTeamMeta> teamMeta,
        CancellationToken ct
    )
    {
        var moves = new List<ActivityMoveDto>();
        foreach (var item in t.Items ?? [])
        {
            if (Ci.Equals(item.Type, "TRADE"))
            {
                if (await TradeMoveAsync(item, teamMeta, ct).ConfigureAwait(false) is { } traded)
                    moves.Add(traded);
                continue;
            }

            var kind = MoveKindOf(item);
            if (kind is null || t.TeamId is not int teamId)
                continue;
            if (await MapWaiverPlayerAsync(item.PlayerId, ct).ConfigureAwait(false) is { } player)
                moves.Add(
                    new ActivityMoveDto(
                        kind,
                        player,
                        TeamIdOf(teamId),
                        TeamNameOf(teamMeta, teamId)
                    )
                );
        }

        return moves;
    }

    // A trade lists each side's incoming players; the item's from-team is the giver.
    private async Task<ActivityMoveDto?> TradeMoveAsync(
        EspnTransactionItem item,
        Dictionary<int, EspnTeamMeta> teamMeta,
        CancellationToken ct
    )
    {
        if (item.ToTeamId is not int to)
            return null;
        var player = await MapWaiverPlayerAsync(item.PlayerId, ct).ConfigureAwait(false);
        if (player is null)
            return null;

        string? giver = null;
        if (item.FromTeamId is int from)
            giver = TeamIdOf(from);
        return new ActivityMoveDto(
            ActivityMoveKinds.Add,
            player,
            TeamIdOf(to),
            TeamNameOf(teamMeta, to),
            giver
        );
    }

    private static string TeamIdOf(int teamId) =>
        $"t{teamId.ToString(CultureInfo.InvariantCulture)}";

    private static string? MoveKindOf(EspnTransactionItem item)
    {
        if (Ci.Equals(item.Type, "ADD"))
            return ActivityMoveKinds.Add;
        return Ci.Equals(item.Type, "DROP") ? ActivityMoveKinds.Drop : null;
    }

    private static string TeamNameOf(Dictionary<int, EspnTeamMeta> teamMeta, int teamId) =>
        teamMeta.TryGetValue(teamId, out var meta)
            ? meta.Abbrev
            : $"Team {teamId.ToString(CultureInfo.InvariantCulture)}";
}
