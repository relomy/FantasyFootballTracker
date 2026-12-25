using System.Globalization;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Infrastructure.Caching;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// What an ESPN mTransactions2 transaction becomes: the waiver list and Recent activity (GLOSSARY
/// "Activity entry"). Both read through one reader (scoring period window, de-dup by transaction
/// id, a failed read throws per docs/adr/0004) but keep their own status vocabularies:
/// <c>NormalizeStatus</c> for waivers, <c>ActivityStatusOf</c> for activity.
/// </summary>
public sealed class EspnTransactions(
    IEspnClient client,
    IOptions<EspnOptions> options,
    IEspnPlayerMapper mapper,
    EspnActivityCache activityCache, // the process-wide Recent activity memory
    ILogger logger
)
{
    private static readonly StringComparer Ci = StringComparer.OrdinalIgnoreCase;

    private readonly EspnOptions _opts = options.Value;

    public async Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
        string leagueId,
        int? week = null,
        CancellationToken ct = default
    )
    {
        var txns = await FetchWaiverTransactionsAsync(leagueId, week, ct).ConfigureAwait(false);

        var site = await FetchLeagueWebsiteSafeAsync(leagueId, ct).ConfigureAwait(false);
        var teamMeta = BuildTeamMetaLookup(site);

        // We only care about WAIVER and FREEAGENT (ignore ROSTER, TRADE_*, etc.)
        var waiverLikeTransactions = txns.Where(t =>
            string.Equals(t.Type, "WAIVER", StringComparison.OrdinalIgnoreCase)
            || string.Equals(t.Type, "FREEAGENT", StringComparison.OrdinalIgnoreCase)
        );

        var result = new List<WaiverEntryDto>();
        foreach (var transaction in waiverLikeTransactions)
        {
            result.Add(
                await BuildWaiverEntryAsync(transaction, teamMeta, ct).ConfigureAwait(false)
            );
        }

        return result;
    }

    private Task<List<EspnTransaction>> FetchWaiverTransactionsAsync(
        string leagueId,
        int? week,
        CancellationToken ct
    ) =>
        // scoringPeriodId is ESPN's native (playoff-inclusive) week numbering; it is
        // intentionally passed through unmapped rather than remapped to a unified
        // cross-provider "week" concept (see issue #15).
        ReadTransactionsAsync(
            leagueId,
            () =>
                week is int requestedWeek
                    ? client.GetWaiversAsync(_opts.Season, leagueId, requestedWeek, ct)
                    : GetAllSeasonWaiversAsync(leagueId, ct),
            ct
        );

    // The one place an ESPN transactions read becomes a failure: it never reads as "no moves"
    // (docs/adr/0004), and an unrequested cancellation is a timeout, not a cancellation.
    private async Task<T> ReadTransactionsAsync<T>(
        string leagueId,
        Func<Task<T>> read,
        CancellationToken ct
    )
    {
        try
        {
            return await ReadTimeout
                .AsFailureAsync(read, "ESPN transactions", ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "ESPN GetTransactionsAsync failed for {LeagueId}", leagueId);
            throw new ProviderUnavailableException(
                $"ESPN transactions for league {leagueId} could not be loaded.",
                ex
            );
        }
    }

    private async Task<EspnLeagueWebsite?> FetchLeagueWebsiteSafeAsync(
        string leagueId,
        CancellationToken ct
    )
    {
        try
        {
            return await client
                .GetLeagueWebsiteAsync(_opts.Season, leagueId, ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "ESPN GetLeagueWebsiteAsync (waivers meta) failed for {LeagueId}",
                leagueId
            );
            return null;
        }
    }

    private static Dictionary<string, EspnMember> BuildMemberLookup(EspnLeagueWebsite? site)
    {
        var swidToMember = new Dictionary<string, EspnMember>(StringComparer.OrdinalIgnoreCase);
        foreach (var member in site?.Members ?? Array.Empty<EspnMember>())
        {
            if (member.Id is { } id && !string.IsNullOrWhiteSpace(id))
            {
                swidToMember.TryAdd(id, member);
            }
        }

        return swidToMember;
    }

    private static Dictionary<int, EspnTeamMeta> BuildTeamMetaLookup(EspnLeagueWebsite? site)
    {
        var swidToMember = BuildMemberLookup(site);

        return (site?.Teams ?? Array.Empty<EspnTeamStub>()).ToDictionary(
            t => t.Id, // int key this time
            t =>
            {
                var abbrev = string.IsNullOrWhiteSpace(t.Abbrev) ? $"Team {t.Id}" : t.Abbrev;
                var firstOwnerSwid = (t.Owners ?? Array.Empty<string>()).FirstOrDefault();
                string? ownerName = null;

                if (
                    !string.IsNullOrWhiteSpace(firstOwnerSwid)
                    && swidToMember.TryGetValue(firstOwnerSwid, out var mem)
                )
                {
                    ownerName = !string.IsNullOrWhiteSpace(mem.LastName)
                        ? $"{mem.FirstName} {mem.LastName}"
                        : mem.DisplayName;
                }

                return new EspnTeamMeta(abbrev, firstOwnerSwid, ownerName);
            }
        );
    }

    // --- Normalize ESPN → our status ---
    private static string NormalizeStatus(EspnTransaction t)
    {
        if (string.Equals(t.Status, "EXECUTED", StringComparison.OrdinalIgnoreCase))
            return "claimed";

        // Any ESPN failure code starts with "FAILED_"
        if (t.Status?.StartsWith("FAILED_", StringComparison.OrdinalIgnoreCase) == true)
            return "failed";

        // default fallback (covers IsPending == true and unknown states alike)
        return "pending";
    }

    private async Task<WaiverEntryDto> BuildWaiverEntryAsync(
        EspnTransaction transaction,
        Dictionary<int, EspnTeamMeta> teamMeta,
        CancellationToken ct
    )
    {
        var items = transaction.Items ?? [];

        // Pull at most one ADD and one DROP (if multiples appear, take first of each for our DTO)
        var add = items.FirstOrDefault(i =>
            string.Equals(i.Type, "ADD", StringComparison.OrdinalIgnoreCase)
        );
        var drop = items.FirstOrDefault(i =>
            string.Equals(i.Type, "DROP", StringComparison.OrdinalIgnoreCase)
        );

        // Determine the acting team: prefer the transaction-level teamId
        var actingTeamId = transaction.TeamId;
        var addedByTeamId = actingTeamId.HasValue ? $"t{actingTeamId.Value}" : null;

        string? addedByTeamName = null;
        string? addedByOwnerId = null;
        string? addedByOwnerName = null;

        if (actingTeamId.HasValue && teamMeta.TryGetValue(actingTeamId.Value, out var meta))
        {
            addedByTeamName = meta.Abbrev;
            addedByOwnerId = meta.OwnerSwid;
            addedByOwnerName = meta.OwnerName;
        }

        // Map players (nullable). Waivers carry an id alone, so name fallback cannot fire; the
        // shared mapper still returns the same CrosswalkHit / Unmapped shape as the roster path.
        var playerAdded = await MapWaiverPlayerAsync(add?.PlayerId, ct).ConfigureAwait(false);
        var playerDropped = await MapWaiverPlayerAsync(drop?.PlayerId, ct).ConfigureAwait(false);

        return new WaiverEntryDto(
            PlayerAdded: playerAdded,
            PlayerDropped: playerDropped,
            Status: NormalizeStatus(transaction),
            AddedByTeamId: addedByTeamId,
            AddedByTeamName: addedByTeamName,
            AddedByOwnerId: addedByOwnerId,
            AddedByOwnerName: addedByOwnerName,
            BidAmount: transaction.BidAmount.HasValue
                ? Convert.ToDecimal(transaction.BidAmount.Value)
                : null
        );
    }

    private async Task<PlayerDto?> MapWaiverPlayerAsync(long? espnPlayerId, CancellationToken ct)
    {
        if (espnPlayerId is null)
            return null;

        // ESPN sometimes uses negative ids for placeholders; let the mapper decide.
        // Id-only reference: the mapper names it from the ESPN player index before falling back.
        var mapping = await mapper
            .Map(new EspnPlayerRef(espnPlayerId.Value.ToString(CultureInfo.InvariantCulture)), ct)
            .ConfigureAwait(false);
        return mapping.Player;
    }

    // ESPN's unfiltered mTransactions2 view only returns recent activity, not the full
    // season. Loop across every scoring period instead and aggregate, de-duped by
    // transaction id (see issue #15).
    private async Task<List<EspnTransaction>> GetAllSeasonWaiversAsync(
        string leagueId,
        CancellationToken ct
    )
    {
        // Deliberately not caught here: without a scoring period range there is no safe
        // fallback loop bound, and silently narrowing to one period would reproduce the
        // exact truncation bug this method exists to fix. Let it propagate to the caller's
        // catch, which reports the read as unavailable.
        var league = await client.GetLeagueAsync(_opts.Season, leagueId, ct).ConfigureAwait(false);

        var status = league?.Status;
        var first = status?.FirstScoringPeriod ?? 1;
        var final = Math.Max(
            first,
            status?.FinalScoringPeriod ?? status?.LatestScoringPeriod ?? first
        );

        return await ReadPeriodsAsync(leagueId, Enumerable.Range(first, final - first + 1), ct)
            .ConfigureAwait(false);
    }

    // Reads each scoring period in turn, de-duped by transaction id. A failed period fails the
    // whole read: a partial window is not "no moves".
    private async Task<List<EspnTransaction>> ReadPeriodsAsync(
        string leagueId,
        IEnumerable<int> periods,
        CancellationToken ct
    )
    {
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var all = new List<EspnTransaction>();

        foreach (var period in periods)
        {
            var periodTxns = await client
                .GetWaiversAsync(_opts.Season, leagueId, period, ct)
                .ConfigureAwait(false);

            foreach (
                var t in periodTxns.Where(t => string.IsNullOrEmpty(t.Id) || seenIds.Add(t.Id))
            )
            {
                all.Add(t);
            }
        }

        return all;
    }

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

/// <summary>A team's abbreviation and first owner, from the league website.</summary>
internal sealed record EspnTeamMeta(string Abbrev, string? OwnerSwid, string? OwnerName);
