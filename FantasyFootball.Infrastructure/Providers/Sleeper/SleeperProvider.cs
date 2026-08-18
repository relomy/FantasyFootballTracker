using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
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

    public async Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default)
    {
        var league = await _api.GetLeagueAsync(leagueId, ct);
        if (league is null)
        {
            _logger.LogInformation("League {LeagueId} not found in Sleeper.", leagueId);
            return null; // let API layer return 404 ProblemDetails
        }

        return new LeagueDto(
            league.league_id,
            league.name,
            league.season,
            Platform: "sleeper",
            Sport: "nfl"
        );
    }

    public async Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default)
    {
        var (users, rosters, snapshot) = await TaskHelpers.WhenAll(
            _api.GetUsersAsync(leagueId, ct),
            _api.GetRostersAsync(leagueId, ct),
            _catalog.GetSnapshotAsync(ct)
        );

        if (users is null || rosters is null)
        {
            _logger.LogInformation(
                "Rosters or users not found for league {LeagueId}. Returning empty roster.",
                leagueId
            );
            return new RosterDto(leagueId, []);
        }

        // map user_id -> (owner display name, username handle, team name from metadata.team_name)
        var usersById = users.ToDictionary(
            u => u.user_id,
            u => new
            {
                OwnerName = u.display_name ?? u.username ?? u.user_id,
                Username = u.username,
                TeamName = u.metadata?.team_name,
            },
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

                // Owner identity tokens: for the owner and each co-owner, surface BOTH the durable
                // user_id and the (mutable) username, so a configured handle or id both match. The
                // ownership service — not this provider — decides which team is the caller's.
                var tokens = new List<string>();
                foreach (
                    var oid in new[] { r.owner_id }.Concat(
                        r.co_owners ?? Enumerable.Empty<string>()
                    )
                )
                {
                    if (string.IsNullOrWhiteSpace(oid))
                        continue;
                    tokens.Add(oid); // user_id token
                    if (
                        usersById.TryGetValue(oid, out var ownerInfo)
                        && !string.IsNullOrWhiteSpace(ownerInfo.Username)
                    )
                    {
                        tokens.Add(ownerInfo.Username!); // username token
                    }
                }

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

        return new RosterDto(leagueId, teams);
    }

    public async Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
        string leagueId,
        int? week = null,
        CancellationToken ct = default
    )
    {
        List<int> weeksToFetch;

        if (week is int requestedWeek)
        {
            // Explicit week filter: fetch exactly that week, no windowing.
            weeksToFetch = new List<int> { requestedWeek };
        }
        else
        {
            // Current week -> last 3 weeks (down to 0)
            var state = await _api.GetNflStateAsync(ct);
            var weekNow = state?.week ?? 1;

            weeksToFetch = new List<int>(3);
            for (int w = weekNow; w >= 0 && weeksToFetch.Count < 3; w--)
                weeksToFetch.Add(w);
        }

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

        // user_id -> { OwnerName, TeamName }
        var usersById = users.ToDictionary(
            u => u.user_id,
            u => new
            {
                OwnerName = u.display_name ?? u.username ?? u.user_id,
                TeamName = u.metadata?.team_name,
            },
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

                // Normalize maps (may be null)
                var adds = t.adds ?? new Dictionary<string, int>();
                var drops = t.drops ?? new Dictionary<string, int>();

                // status: complete -> claimed, else pending
                var status = string.Equals(t.status, "complete", StringComparison.OrdinalIgnoreCase)
                    ? "claimed"
                    : "pending";

                // We want to emit:
                // 1) add+drop pairs (same roster) when possible,
                // 2) add-only for remaining adds,
                // 3) drop-only for remaining drops.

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
                    var teamId = $"r{rosterId}";
                    teamInfoByRosterId.TryGetValue(rosterId, out var info);

                    PlayerDto? playerAdded = MapPlayerOrNull(addedPlayerId, snapshot);
                    PlayerDto? playerDropped = null;

                    if (dropsByRoster.TryGetValue(rosterId, out var q) && q.Count > 0)
                    {
                        var droppedPlayerId = q.Dequeue();
                        playerDropped = MapPlayerOrNull(droppedPlayerId, snapshot);
                    }

                    result.Add(
                        new WaiverEntryDto(
                            PlayerAdded: playerAdded,
                            PlayerDropped: playerDropped, // may be null (add-only)
                            Status: status,
                            AddedByTeamId: teamId,
                            AddedByTeamName: info.teamName,
                            AddedByOwnerId: info.ownerId,
                            AddedByOwnerName: info.ownerName,
                            BidAmount: t.settings?.WaiverBid is int bid
                                ? Convert.ToDecimal(bid)
                                : (decimal?)null
                        )
                    );

                    handledAdds.Add(addedPlayerId);
                }

                // Add-only leftovers (unlikely, but in case we skipped something above)
                foreach (
                    var (addedPlayerId, rosterId) in adds.Where(kv => !handledAdds.Contains(kv.Key))
                )
                {
                    var teamId = $"r{rosterId}";
                    teamInfoByRosterId.TryGetValue(rosterId, out var info);

                    result.Add(
                        new WaiverEntryDto(
                            PlayerAdded: MapPlayerOrNull(addedPlayerId, snapshot),
                            PlayerDropped: null,
                            Status: status,
                            AddedByTeamId: teamId,
                            AddedByTeamName: info.teamName,
                            AddedByOwnerId: info.ownerId,
                            AddedByOwnerName: info.ownerName,
                            BidAmount: t.settings?.WaiverBid is int bid
                                ? Convert.ToDecimal(bid)
                                : (decimal?)null
                        )
                    );
                }

                // Drop-only leftovers (any remaining drops in any roster queue)
                foreach (var (rosterId, q) in dropsByRoster)
                {
                    while (q.Count > 0)
                    {
                        var droppedPlayerId = q.Dequeue();
                        var teamId = $"r{rosterId}";
                        teamInfoByRosterId.TryGetValue(rosterId, out var info);

                        result.Add(
                            new WaiverEntryDto(
                                PlayerAdded: null,
                                PlayerDropped: MapPlayerOrNull(droppedPlayerId, snapshot),
                                Status: status,
                                AddedByTeamId: teamId,
                                AddedByTeamName: info.teamName,
                                AddedByOwnerId: info.ownerId,
                                AddedByOwnerName: info.ownerName,
                                BidAmount: t.settings?.WaiverBid is int bid
                                    ? Convert.ToDecimal(bid)
                                    : (decimal?)null
                            )
                        );
                    }
                }
            }
        }

        return result;
    }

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
