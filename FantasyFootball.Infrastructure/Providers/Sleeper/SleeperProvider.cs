using System.Collections.Concurrent;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

public sealed class SleeperProvider : IFantasyProvider
{
    private readonly SleeperApiClient _api;
    private readonly IPlayersCatalog _catalog;
    private readonly ILogger<SleeperProvider> _logger;

    public SleeperProvider(
        SleeperApiClient api,
        IPlayersCatalog catalog,
        ILogger<SleeperProvider> log
    )
    {
        _api = api;
        _catalog = catalog;
        _logger = log; // discard for now
    }

    // Sleeper issues a NEW league id every season (the old one stays frozen at last season's
    // final rosters). Configured ids are resolved forward to the current-season successor so the
    // tracker never reports stale ownership. Results are cached briefly; failures fall back to the
    // configured id.
    private static readonly TimeSpan RolloverTtl = TimeSpan.FromHours(1);
    private const int MaxRolloverHops = 5;
    private readonly ConcurrentDictionary<string, (string Id, DateTimeOffset Expires)> _rollover =
        new(StringComparer.Ordinal);

    private async Task<string> ResolveCurrentLeagueIdAsync(string leagueId, CancellationToken ct)
    {
        if (_rollover.TryGetValue(leagueId, out var hit) && hit.Expires > DateTimeOffset.UtcNow)
            return hit.Id;

        var resolved = leagueId;
        try
        {
            var state = await _api.GetNflStateAsync(ct);
            if (int.TryParse(state?.league_season, out var currentSeason))
            {
                for (var hop = 0; hop < MaxRolloverHops; hop++)
                {
                    var league = await _api.GetLeagueAsync(resolved, ct);
                    if (league is null || league.season >= currentSeason)
                        break;

                    var next = await FindSuccessorAsync(resolved, currentSeason, ct);
                    if (next is null)
                        break;
                    _logger.LogInformation(
                        "Sleeper league {From} ({Season}) rolled over to {To}.",
                        resolved,
                        league.season,
                        next
                    );
                    resolved = next;
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Sleeper rollover lookup failed for league {LeagueId}.",
                leagueId
            );
            return leagueId; // not cached: retry next call
        }

        _rollover[leagueId] = (resolved, DateTimeOffset.UtcNow + RolloverTtl);
        return resolved;
    }

    // The successor is the league whose previous_league_id is this one. Sleeper has no "next"
    // pointer, so look through the current-season leagues of this league's members.
    private async Task<string?> FindSuccessorAsync(
        string leagueId,
        int currentSeason,
        CancellationToken ct
    )
    {
        var users = await _api.GetUsersAsync(leagueId, ct);
        foreach (var user in users)
        {
            var leagues = await _api.GetUserLeaguesAsync(user.user_id, currentSeason, ct);
            var match = leagues.FirstOrDefault(l => l.previous_league_id == leagueId);
            if (match is not null)
                return match.league_id;
        }
        return null;
    }

    public async Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default)
    {
        var configuredId = leagueId;
        leagueId = await ResolveCurrentLeagueIdAsync(leagueId, ct);
        var league = await _api.GetLeagueAsync(leagueId, ct);
        if (league is null)
        {
            _logger.LogInformation("League {LeagueId} not found in Sleeper.", leagueId);
            return null; // let API layer return 404 ProblemDetails
        }

        _lineups[configuredId] = (
            DecodeLineup(league.roster_positions),
            DateTimeOffset.UtcNow + RolloverTtl
        );
        return new LeagueDto(
            configuredId,
            league.name,
            league.season,
            Platform: "sleeper",
            Sport: "nfl"
        );
    }

    // The lineup decoded from each league payload GetLeagueAsync fetched, keyed by configured id,
    // so the ownership path (which reads the league name first) costs no extra request.
    private readonly ConcurrentDictionary<
        string,
        (IReadOnlySet<string>? Lineup, DateTimeOffset Expires)
    > _lineups = new(StringComparer.Ordinal);

    public async Task<IReadOnlySet<string>?> GetLineupPositionsAsync(
        string leagueId,
        CancellationToken ct = default
    )
    {
        if (CachedLineup(leagueId) is { } hit)
            return hit.Lineup;
        await GetLeagueAsync(leagueId, ct);
        return CachedLineup(leagueId)?.Lineup;
    }

    private (IReadOnlySet<string>? Lineup, DateTimeOffset Expires)? CachedLineup(string leagueId) =>
        _lineups.TryGetValue(leagueId, out var hit) && hit.Expires > DateTimeOffset.UtcNow
            ? hit
            : null;

    private static IReadOnlySet<string>? DecodeLineup(List<string>? rosterPositions) =>
        rosterPositions is null
            ? null
            : LineupPositions.FromSlots(rosterPositions, SlotEligibility);

    // Decided positions each roster_positions token can start. Flex eligibility follows
    // ffverse/ffscrapr's Sleeper starter positions; bench and IDP slots start none of them.
    private static readonly Dictionary<string, string[]> SlotEligibility = new(
        StringComparer.Ordinal
    )
    {
        ["QB"] = ["QB"],
        ["RB"] = ["RB"],
        ["WR"] = ["WR"],
        ["TE"] = ["TE"],
        ["K"] = ["K"],
        ["DEF"] = ["DEF"],
        ["FLEX"] = ["RB", "WR", "TE"],
        ["WRRB_FLEX"] = ["RB", "WR"],
        ["REC_FLEX"] = ["WR", "TE"],
        ["SUPER_FLEX"] = ["QB", "RB", "WR", "TE"],
        ["DL"] = [],
        ["LB"] = [],
        ["DB"] = [],
        ["IDP_FLEX"] = [],
        ["BN"] = [],
    };

    public async Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default)
    {
        var configuredId = leagueId;
        leagueId = await ResolveCurrentLeagueIdAsync(leagueId, ct);
        var (users, rosters, snapshot) = await TaskHelpers.WhenAll(
            _api.GetUsersAsync(leagueId, ct),
            _api.GetRostersAsync(leagueId, ct),
            _catalog.GetSnapshotAsync(ct)
        );

        // A missing rosters payload must never read as a loaded-but-empty league (docs/adr/0004).
        // Users are never null here: the client coalesces a null users payload to an empty list.
        if (rosters is null)
        {
            throw new ProviderUnavailableException(
                $"Sleeper rosters for league {leagueId} could not be loaded."
            );
        }

        // map user_id -> (owner display name, team name from metadata.team_name)
        var usersById = users.ToDictionary(
            u => u.user_id,
            u => new { OwnerName = u.display_name ?? u.user_id, TeamName = u.metadata?.team_name },
            StringComparer.Ordinal
        );
        var teams = new List<TeamWithPlayersDto>();

        foreach (var r in rosters)
        {
            if (r.owner_id is not null && usersById.TryGetValue(r.owner_id, out var info))
            {
                // prefer user-defined team name from /users metadata; fallback to "Team {roster_id}"
                var ownerName = info.OwnerName ?? "Unassigned";
                var teamName = info.TeamName ?? $"Team {ownerName}";

                // Owner identity tokens: the durable user_id of the owner and each co-owner. The
                // league users payload carries no username, so a configured handle is resolved to a
                // user_id by IMyTeamIdentity. The matcher — not this provider — decides which team
                // is the caller's.
                var tokens = new[] { r.owner_id }
                    .Concat(r.co_owners ?? Enumerable.Empty<string>())
                    .Where(oid => !string.IsNullOrWhiteSpace(oid))
                    .ToList();

                var team = new TeamDto($"r{r.roster_id}", teamName, ownerName)
                {
                    OwnerIdentityTokens = tokens.Distinct(StringComparer.Ordinal).ToList(),
                };

                var playerDtos = new List<PlayerDto>();
                foreach (var pid in r.players ?? Enumerable.Empty<string>())
                {
                    var dto = MapPlayer(pid, snapshot);
                    playerDtos.Add(dto);
                }

                teams.Add(new TeamWithPlayersDto(team, playerDtos));
            }
        }

        return new RosterDto(configuredId, teams);
    }

    public async Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
        string leagueId,
        int? week = null,
        CancellationToken ct = default
    )
    {
        leagueId = await ResolveCurrentLeagueIdAsync(leagueId, ct);
        var weeksToFetch = await ResolveWeeksToFetch(week, ct);

        // Fetch in parallel
        var usersTask = _api.GetUsersAsync(leagueId, ct);
        var rostersTask = _api.GetRostersAsync(leagueId, ct);
        var snapshotTask = _catalog.GetSnapshotAsync(ct);

        // keep (week, task) pairs so we can preserve newest->oldest reliably
        var txnPairs = weeksToFetch
            .Select(w => (week: w, task: _api.GetTransactionsAsync(leagueId, w, ct)))
            .ToArray();

        await Task.WhenAll(
            new Task[] { usersTask, rostersTask, snapshotTask }.Concat(txnPairs.Select(p => p.task))
        );

        var users = usersTask.Result ?? new List<SleeperUser>();
        var rosters = rostersTask.Result ?? new List<SleeperRoster>();
        var snapshot = snapshotTask.Result;

        var teamInfoByRosterId = BuildTeamInfoByRosterId(users, rosters);

        var result = new List<WaiverEntryDto>();
        var seenTxnIds = new HashSet<string>(StringComparer.Ordinal);

        // Newest -> oldest week
        foreach (var (_, tTask) in txnPairs.OrderByDescending(p => p.week))
        {
            var txns = tTask.Result ?? Array.Empty<SleeperTransaction>();

            foreach (
                var t in txns.Where(x =>
                    string.Equals(x.type, "waiver", StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                // de-dupe by transaction id (defensive)
                if (!string.IsNullOrEmpty(t.transaction_id) && !seenTxnIds.Add(t.transaction_id))
                    continue;

                AppendWaiverEntries(t, teamInfoByRosterId, snapshot, result);
            }
        }

        return result;
    }

    private async Task<List<int>> ResolveWeeksToFetch(int? week, CancellationToken ct)
    {
        if (week is int requestedWeek)
        {
            // Explicit week filter: fetch exactly that week, no windowing.
            return new List<int> { requestedWeek };
        }

        // Current week -> last 3 weeks (down to 0)
        var state = await _api.GetNflStateAsync(ct);
        var weekNow = state?.week ?? 1;

        var weeksToFetch = new List<int>(3);
        for (int w = weekNow; w >= 0 && weeksToFetch.Count < 3; w--)
            weeksToFetch.Add(w);
        return weeksToFetch;
    }

    private static Dictionary<
        int,
        (string? ownerId, string teamName, string ownerName)
    > BuildTeamInfoByRosterId(List<SleeperUser> users, List<SleeperRoster> rosters)
    {
        // user_id -> { OwnerName, TeamName }
        var usersById = users.ToDictionary(
            u => u.user_id,
            u => new { OwnerName = u.display_name ?? u.user_id, TeamName = u.metadata?.team_name },
            StringComparer.Ordinal
        );

        // roster_id -> (ownerId, teamName, ownerName)
        var teamInfoByRosterId =
            new Dictionary<int, (string? ownerId, string teamName, string ownerName)>();
        foreach (var r in rosters)
        {
            string? ownerId = r.owner_id;
            string teamName;
            string ownerName;

            if (ownerId is not null && usersById.TryGetValue(ownerId, out var ui))
            {
                ownerName = ui.OwnerName ?? "Unassigned";
                teamName = ui.TeamName ?? $"Team {ownerName}";
            }
            else
            {
                ownerName = "Unassigned";
                teamName = $"Team {r.roster_id}";
            }

            teamInfoByRosterId[r.roster_id] = (ownerId, teamName, ownerName);
        }

        return teamInfoByRosterId;
    }

    /// <summary>
    /// Emits, for a single waiver transaction: add+drop pairs (same roster) when possible,
    /// add-only for remaining adds, then drop-only for remaining drops.
    /// </summary>
    private static void AppendWaiverEntries(
        SleeperTransaction t,
        Dictionary<int, (string? ownerId, string teamName, string ownerName)> teamInfoByRosterId,
        PlayersSnapshot snapshot,
        List<WaiverEntryDto> result
    )
    {
        var adds = t.adds ?? new Dictionary<string, int>();
        var drops = t.drops ?? new Dictionary<string, int>();
        var status = string.Equals(t.status, "complete", StringComparison.OrdinalIgnoreCase)
            ? "claimed"
            : "pending";
        decimal? bidAmount = t.settings?.WaiverBid is int bid ? Convert.ToDecimal(bid) : null;

        // Build a multimap rosterId -> queue of dropped playerIds
        var dropsByRoster = new Dictionary<int, Queue<string>>();
        foreach (var (playerId, rosterId) in drops)
        {
            if (!dropsByRoster.TryGetValue(rosterId, out var q))
                dropsByRoster[rosterId] = q = new Queue<string>();
            q.Enqueue(playerId);
        }

        // First, emit pairs for every add where a drop exists for that roster
        var handledAdds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (addedPlayerId, rosterId) in adds)
        {
            teamInfoByRosterId.TryGetValue(rosterId, out var info);

            PlayerDto? playerDropped = null;
            if (dropsByRoster.TryGetValue(rosterId, out var q) && q.Count > 0)
            {
                playerDropped = MapPlayerOrNull(q.Dequeue(), snapshot);
            }

            result.Add(
                BuildWaiverEntry(
                    MapPlayerOrNull(addedPlayerId, snapshot),
                    playerDropped, // may be null (add-only)
                    status,
                    rosterId,
                    info,
                    bidAmount
                )
            );

            handledAdds.Add(addedPlayerId);
        }

        // Add-only leftovers (unlikely, but in case we skipped something above)
        foreach (var (addedPlayerId, rosterId) in adds.Where(kv => !handledAdds.Contains(kv.Key)))
        {
            teamInfoByRosterId.TryGetValue(rosterId, out var info);
            result.Add(
                BuildWaiverEntry(
                    MapPlayerOrNull(addedPlayerId, snapshot),
                    null,
                    status,
                    rosterId,
                    info,
                    bidAmount
                )
            );
        }

        // Drop-only leftovers (any remaining drops in any roster queue)
        foreach (var (rosterId, q) in dropsByRoster)
        {
            teamInfoByRosterId.TryGetValue(rosterId, out var info);
            while (q.Count > 0)
            {
                result.Add(
                    BuildWaiverEntry(
                        null,
                        MapPlayerOrNull(q.Dequeue(), snapshot),
                        status,
                        rosterId,
                        info,
                        bidAmount
                    )
                );
            }
        }
    }

    private static WaiverEntryDto BuildWaiverEntry(
        PlayerDto? playerAdded,
        PlayerDto? playerDropped,
        string status,
        int rosterId,
        (string? ownerId, string teamName, string ownerName) info,
        decimal? bidAmount
    ) =>
        new(
            PlayerAdded: playerAdded,
            PlayerDropped: playerDropped,
            Status: status,
            AddedByTeamId: $"r{rosterId}",
            AddedByTeamName: info.teamName,
            AddedByOwnerId: info.ownerId,
            AddedByOwnerName: info.ownerName,
            BidAmount: bidAmount
        );

    private static PlayerDto MapPlayer(string playerId, PlayersSnapshot snapshot)
    {
        if (snapshot.TryGet(playerId, out var p))
        {
            return new PlayerDto(playerId, p.FullName, p.Position, p.NflTeam);
        }

        // unknown player (edge cases)
        return new PlayerDto(playerId, playerId, "UNK", "FA");
    }

    private static PlayerDto? MapPlayerOrNull(string? playerId, PlayersSnapshot snapshot)
    {
        if (string.IsNullOrWhiteSpace(playerId))
            return null;
        return MapPlayer(playerId, snapshot);
    }
}

file static class TaskHelpers
{
    public static async Task<(T1, T2, T3)> WhenAll<T1, T2, T3>(
        Task<T1> t1,
        Task<T2> t2,
        Task<T3> t3
    ) =>
        (
            await t1.ConfigureAwait(false),
            await t2.ConfigureAwait(false),
            await t3.ConfigureAwait(false)
        );

    public static async Task<(T1, T2, T3, T4)> WhenAll<T1, T2, T3, T4>(
        Task<T1> t1,
        Task<T2> t2,
        Task<T3> t3,
        Task<T4> t4
    ) =>
        (
            await t1.ConfigureAwait(false),
            await t2.ConfigureAwait(false),
            await t3.ConfigureAwait(false),
            await t4.ConfigureAwait(false)
        );
}
