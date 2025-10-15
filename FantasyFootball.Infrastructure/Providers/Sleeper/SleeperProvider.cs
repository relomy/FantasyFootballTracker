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

        // map user_id -> (owner display name, team name from metadata.team_name if present)
        var usersById = users.ToDictionary(
            u => u.user_id,
            u => new
            {
                OwnerName = u.display_name ?? u.username ?? u.user_id,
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
                var teamName = info.TeamName ?? $"Team {r.roster_id}";

                var team = new TeamDto($"r{r.roster_id}", teamName, ownerName);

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
        CancellationToken ct = default
    )
    {
        var state = await _api.GetNflStateAsync(ct);
        var week = state?.week ?? 1;

        var (users, rosters, txns, snapshot) = await TaskHelpers.WhenAll(
            _api.GetUsersAsync(leagueId, ct),
            _api.GetRostersAsync(leagueId, ct),
            _api.GetTransactionsAsync(leagueId, week, ct),
            _catalog.GetSnapshotAsync(ct)
        );

        var usersById = users.ToDictionary(
            u => u.user_id,
            u => u.display_name,
            StringComparer.Ordinal
        );

        // map roster_id → (owner_id, name)
        var teamInfoByRosterId = new Dictionary<int, (string? ownerId, string displayName)>();
        foreach (var r in rosters)
        {
            string? name = null;
            if (r.owner_id is not null && usersById.TryGetValue(r.owner_id, out var n))
            {
                name = n;
            }

            teamInfoByRosterId[r.roster_id] = (r.owner_id, name ?? $"Team {r.roster_id}");
        }

        var result = new List<WaiverEntryDto>();

        foreach (
            var t in txns.Where(t =>
                string.Equals(t.type, "waiver", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            if (t.adds is null || t.adds.Count == 0)
            {
                continue;
            }

            foreach (var (playerId, rosterId) in t.adds)
            {
                var teamId = $"r{rosterId}";
                teamInfoByRosterId.TryGetValue(rosterId, out var teamInfo);

                var status = string.Equals(t.status, "complete", StringComparison.OrdinalIgnoreCase)
                    ? "claimed"
                    : "pending";

                result.Add(
                    new WaiverEntryDto(
                        Player: MapPlayer(playerId, snapshot),
                        Status: status,
                        AddedByTeamId: teamId,
                        AddedByTeamName: teamInfo.displayName,
                        AddedByOwnerId: teamInfo.ownerId,
                        BidAmount: t.settings?.WaiverBid is int bid
                            ? Convert.ToDecimal(bid)
                            : (decimal?)null
                    )
                );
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
