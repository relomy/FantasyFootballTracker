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
    private readonly SleeperLeagueReader _leagues;
    private readonly IPlayersCatalog _catalog;
    private readonly ILogger<SleeperProvider> _logger;

    // Configured ids resolve forward to their current-season successor through the reader, which
    // also keeps each league payload (name, lineup) and transaction round in the process-wide
    // SleeperCache, keyed by the resolved id so a rollover never serves last season's lineup.
    public SleeperProvider(
        SleeperApiClient api,
        SleeperLeagueReader leagues,
        IPlayersCatalog catalog,
        ILogger<SleeperProvider> log
    )
    {
        _api = api;
        _leagues = leagues;
        _catalog = catalog;
        _logger = log;
    }

    public async Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default)
    {
        var resolved = await _leagues.ResolveCurrentLeagueIdAsync(leagueId, ct);
        var league = await _leagues.GetLeagueAsync(resolved, ct);
        if (league is null)
        {
            _logger.LogInformation("League {LeagueId} not found in Sleeper.", resolved);
            return null; // let API layer return 404 ProblemDetails
        }

        return new LeagueDto(
            leagueId,
            league.name,
            league.season,
            Platform: "sleeper",
            Sport: "nfl"
        );
    }

    public async Task<IReadOnlySet<string>?> GetLineupPositionsAsync(
        string leagueId,
        CancellationToken ct = default
    )
    {
        var resolved = await _leagues.ResolveCurrentLeagueIdAsync(leagueId, ct);
        var league = await _leagues.GetLeagueAsync(resolved, ct);
        return DecodeLineup(league?.roster_positions);
    }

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
        leagueId = await _leagues.ResolveCurrentLeagueIdAsync(leagueId, ct);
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

        var teamInfoByRosterId = BuildTeamInfoByRosterId(users, rosters);
        var userIds = users.Select(u => u.user_id).ToHashSet(StringComparer.Ordinal);
        var teams = new List<TeamWithPlayersDto>();

        foreach (var r in rosters)
        {
            var (_, teamName, ownerName) = teamInfoByRosterId[r.roster_id];

            var team = new TeamDto(TeamIds.ForRoster(r.roster_id), teamName, ownerName)
            {
                OwnerIdentityTokens = OwnerTokens(r, userIds),
            }.WithStandings(r.settings);

            var playerDtos = new List<PlayerDto>();
            foreach (var pid in r.players ?? Enumerable.Empty<string>())
            {
                playerDtos.Add(MapPlayer(pid, snapshot) with { Slot = SlotOf(pid, r) });
            }

            teams.Add(new TeamWithPlayersDto(team, playerDtos));
        }

        return new RosterDto(configuredId, teams);
    }

    // Owner identity tokens: the durable user_id of the owner and each co-owner. The league users
    // payload carries no username, so a configured handle is resolved to a user_id by
    // IMyTeamIdentity. The matcher — not this provider — decides which team is the caller's. An
    // ownerless roster (null or unknown owner_id) is kept as "Unassigned" with no identity
    // tokens, so it is never the caller's team.
    private static List<string> OwnerTokens(SleeperRoster roster, HashSet<string> userIds)
    {
        if (roster.owner_id is null || !userIds.Contains(roster.owner_id))
            return [];

        return new[] { roster.owner_id }
            .Concat(roster.co_owners ?? Enumerable.Empty<string>())
            .Where(oid => !string.IsNullOrWhiteSpace(oid))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    public async Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
        string leagueId,
        int? week = null,
        CancellationToken ct = default
    )
    {
        leagueId = await _leagues.ResolveCurrentLeagueIdAsync(leagueId, ct);
        var weeksToFetch = await ResolveWeeksToFetch(week, ct);

        // Fetch in parallel
        var usersTask = _api.GetUsersAsync(leagueId, ct);
        var rostersTask = _api.GetRostersAsync(leagueId, ct);
        var snapshotTask = _catalog.GetSnapshotAsync(ct);

        // keep (week, task) pairs so we can preserve newest->oldest reliably
        var txnPairs = weeksToFetch
            .Select(w => (week: w, task: _leagues.GetTransactionsAsync(leagueId, w, ct)))
            .ToArray();

        await Task.WhenAll(
            new Task[] { usersTask, rostersTask, snapshotTask }.Concat(txnPairs.Select(p => p.task))
        );

        // All tasks have completed; awaiting them reads the results without blocking.
        var users = await usersTask ?? new List<SleeperUser>();
        var rosters = await rostersTask ?? new List<SleeperRoster>();
        var snapshot = await snapshotTask;

        var teamInfoByRosterId = BuildTeamInfoByRosterId(users, rosters);

        var result = new List<WaiverEntryDto>();
        var seenTxnIds = new HashSet<string>(StringComparer.Ordinal);

        // Newest -> oldest week
        foreach (var (_, tTask) in txnPairs.OrderByDescending(p => p.week))
        {
            var txns = await tTask ?? Array.Empty<SleeperTransaction>();

            foreach (var t in txns.Where(IsLiveWaiverClaim))
            {
                // de-dupe by transaction id (defensive)
                if (!string.IsNullOrEmpty(t.transaction_id) && !seenTxnIds.Add(t.transaction_id))
                    continue;

                AppendWaiverEntries(t, teamInfoByRosterId, snapshot, result);
            }
        }

        return result;
    }

    public async Task<IReadOnlyList<ActivityEntryDto>> GetActivityAsync(
        string leagueId,
        int weeks = 2,
        CancellationToken ct = default
    )
    {
        leagueId = await _leagues.ResolveCurrentLeagueIdAsync(leagueId, ct);

        // The current leg and the ones before it, from the same round the waiver list starts at.
        var state = await _leagues.GetStateAsync(ct);
        var current = SleeperRounds.Current(state);
        var legs = Enumerable
            .Range(0, Math.Max(1, weeks))
            .Select(i => current - i)
            .Where(l => l >= 0);

        var usersTask = _api.GetUsersAsync(leagueId, ct);
        var rostersTask = _api.GetRostersAsync(leagueId, ct);
        var snapshotTask = _catalog.GetSnapshotAsync(ct);
        var legTasks = legs.Select(l => _leagues.GetTransactionsAsync(leagueId, l, ct)).ToArray();
        await Task.WhenAll(new Task[] { usersTask, rostersTask, snapshotTask }.Concat(legTasks));

        var teamNames = BuildTeamInfoByRosterId(
                await usersTask ?? new List<SleeperUser>(),
                await rostersTask ?? new List<SleeperRoster>()
            )
            .ToDictionary(kv => kv.Key, kv => kv.Value.teamName);
        var snapshot = await snapshotTask;

        var entries = new List<ActivityEntryDto>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var legTask in legTasks)
        {
            foreach (var t in await legTask ?? Array.Empty<SleeperTransaction>())
            {
                if (
                    SleeperActivityEntries.From(t, teamNames, snapshot) is { } entry
                    && seen.Add(entry.Id)
                )
                    entries.Add(entry);
            }
        }

        return entries
            .OrderByDescending(e => e.At)
            .ThenBy(e => e.Id, StringComparer.Ordinal)
            .ToList();
    }

    // Sleeper publishes no defense ranks.
    public Task<DefenseRanks> GetDefenseRanksAsync(
        string leagueId,
        CancellationToken ct = default
    ) => Task.FromResult(DefenseRanks.NotOffered);

    public async Task<PlayoffsDto> GetPlayoffsAsync(string leagueId, CancellationToken ct = default)
    {
        leagueId = await _leagues.ResolveCurrentLeagueIdAsync(leagueId, ct);
        var season = SleeperPlayoffSeason.From(
            await _leagues.GetLeagueAsync(leagueId, ct),
            await _leagues.GetStateAsync(ct)
        );
        if (season is null)
            return new PlayoffsDto(null);

        var reads = await SleeperPlayoffReads.ReadAsync(_api, leagueId, season, ct);
        var tree = SleeperPlayoffTree.Build(reads.Games, season.Rounds);
        var mapper = new SleeperPlayoffBracketMapper(
            season,
            tree,
            SleeperPlayoffSeeds.Of(reads.Rosters, tree),
            BuildTeamInfoByRosterId(reads.Users, reads.Rosters)
                .ToDictionary(kv => kv.Key, kv => kv.Value.teamName),
            reads.Matchups
        );
        return new PlayoffsDto(mapper.Bracket());
    }

    public async Task<MatchupDto> GetMatchupAsync(
        string leagueId,
        string teamId,
        CancellationToken ct = default
    )
    {
        // The state's week is the matchup week; its leg turns over on Wednesday, so it is not.
        var season = await _leagues.GetNflSeasonAsync(ct);
        if (season?.RegularSeasonWeek is not int week)
            return MatchupDto.None();
        if (!TeamIds.TryRosterId(teamId, out var rosterId))
            return MatchupDto.None(week);

        leagueId = await _leagues.ResolveCurrentLeagueIdAsync(leagueId, ct);
        var (entries, users, rosters, snapshot) = await TaskHelpers.WhenAll(
            SleeperPlayoffReads.MatchupsAsync(_api, leagueId, week, ct),
            _api.GetUsersAsync(leagueId, ct),
            _api.GetRostersAsync(leagueId, ct),
            _catalog.GetSnapshotAsync(ct)
        );

        if (rosters is null)
        {
            throw new ProviderUnavailableException(
                $"Sleeper matchups for league {leagueId} could not be loaded."
            );
        }

        if (SleeperMatchups.OpponentOf(entries, rosterId) is not { } opponent)
            return MatchupDto.None(week);

        var info = BuildTeamInfoByRosterId(users, rosters);
        if (!info.TryGetValue(opponent.roster_id, out var team))
            return MatchupDto.None(week);

        var starters = SleeperMatchups
            .StarterIds(opponent)
            .Select(id => MapPlayer(id, snapshot) with { Slot = RosterSlot.Starter })
            .ToList();
        return MatchupDto.Paired(
            week,
            new TeamDto(TeamIds.ForRoster(opponent.roster_id), team.teamName, team.ownerName),
            starters,
            // The state's week is still being played.
            new MatchupScores(
                SleeperScore.Of(entries.First(e => e.roster_id == rosterId), over: false),
                SleeperScore.Of(opponent, over: false)
            )
        );
    }

    // A failed or cancelled claim never happened, so it is neither claimed nor pending.
    private static bool IsLiveWaiverClaim(SleeperTransaction t) =>
        string.Equals(t.type, "waiver", StringComparison.OrdinalIgnoreCase)
        && !SleeperTransactionRules.IsLeftOut(t.status);

    private async Task<List<int>> ResolveWeeksToFetch(int? week, CancellationToken ct)
    {
        if (week is int requestedWeek)
        {
            // Explicit week filter: fetch exactly that week, no windowing.
            return new List<int> { requestedWeek };
        }

        // Current week -> last 3 weeks (down to 0)
        var state = await _leagues.GetStateAsync(ct);
        var weekNow = SleeperRounds.Current(state);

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
                teamName = TeamIds.FallbackName(r.roster_id);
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
        var status = SleeperTransactionRules.IsComplete(t.status) ? "claimed" : "pending";
        var bidAmount = SleeperTransactionRules.BidOf(t);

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
            AddedByTeamId: TeamIds.ForRoster(rosterId),
            AddedByTeamName: info.teamName,
            AddedByOwnerId: info.ownerId,
            AddedByOwnerName: info.ownerName,
            BidAmount: bidAmount
        );

    // Sleeper's "0" in starters is an empty-slot sentinel, never a player; it matches no rostered
    // id, so the lookup ignores it. Taxi folds into Bench. A payload without starters can't tell
    // starter from bench, so those players read Unknown (not Bench), though reserve is still
    // Reserve.
    private static RosterSlot SlotOf(string playerId, SleeperRoster roster)
    {
        if (roster.starters?.Contains(playerId, StringComparer.Ordinal) == true)
            return RosterSlot.Starter;
        if (roster.reserve?.Contains(playerId, StringComparer.Ordinal) == true)
            return RosterSlot.Reserve;
        return roster.starters is null ? RosterSlot.Unknown : RosterSlot.Bench;
    }

    private static PlayerDto MapPlayer(string playerId, PlayersSnapshot snapshot) =>
        SleeperTransactionRules.TryGetPlayer(playerId, snapshot, out var player)
            ? player
            : new PlayerDto(playerId, playerId, "UNK", "FA"); // unknown player (edge cases)

    private static PlayerDto? MapPlayerOrNull(string? playerId, PlayersSnapshot snapshot)
    {
        if (string.IsNullOrWhiteSpace(playerId))
            return null;
        return MapPlayer(playerId, snapshot);
    }
}
