using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

public sealed class SleeperProvider : IFantasyProvider
{
    private readonly SleeperApiClient _api;
    private readonly SleeperPlayersCache _playersCache;

    public SleeperProvider(
        SleeperApiClient api,
        SleeperPlayersCache playersCache,
        ILogger<SleeperProvider> log
    )
    {
        _api = api;
        _playersCache = playersCache;
        _ = log; // discard for now
    }

    public async Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default)
    {
        var league = await _api.GetLeagueAsync(leagueId, ct);
        if (league is null)
            return null;

        return new LeagueDto(
            LeagueId: league.league_id,
            Name: league.name,
            Season: league.season,
            Platform: "sleeper",
            Sport: string.IsNullOrWhiteSpace(league.sport) ? "nfl" : league.sport
        );
    }

    public async Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default)
    {
        var (users, rosters, players) = await TaskHelpers.WhenAll(
            _api.GetUsersAsync(leagueId, ct),
            _api.GetRostersAsync(leagueId, ct),
            _playersCache.GetAsync(ct)
        );

        var usersById = users.ToDictionary(
            u => u.user_id,
            u => u.display_name,
            StringComparer.Ordinal
        );
        var teams = new List<TeamWithPlayersDto>();

        foreach (var r in rosters)
        {
            var ownerName =
                (r.owner_id is not null && usersById.TryGetValue(r.owner_id, out var nm))
                    ? nm
                    : "Unassigned";
            var team = new TeamDto($"r{r.roster_id}", $"Team {r.roster_id}", ownerName);

            var playerDtos = new List<PlayerDto>();
            foreach (var pid in r.players ?? Enumerable.Empty<string>())
            {
                var dto = MapPlayer(pid, players);
                playerDtos.Add(dto);
            }

            teams.Add(new TeamWithPlayersDto(team, playerDtos));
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

        var (rosters, txns, players) = await TaskHelpers.WhenAll(
            _api.GetRostersAsync(leagueId, ct),
            _api.GetTransactionsAsync(leagueId, week, ct),
            _playersCache.GetAsync(ct)
        );

        var teamIdByRosterId = rosters.ToDictionary(r => r.roster_id, r => $"r{r.roster_id}");
        var result = new List<WaiverEntryDto>();

        foreach (
            var t in txns.Where(t =>
                string.Equals(t.type, "waiver", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            if (t.adds is null || t.adds.Count == 0)
                continue;

            foreach (var (playerId, rosterIdStr) in t.adds)
            {
                if (!int.TryParse(rosterIdStr, out var rosterId))
                    continue;

                teamIdByRosterId.TryGetValue(rosterId, out var teamId);
                var status = string.Equals(t.status, "complete", StringComparison.OrdinalIgnoreCase)
                    ? "claimed"
                    : "pending";

                result.Add(
                    new WaiverEntryDto(
                        Player: MapPlayer(playerId, players),
                        Status: status,
                        AddedByTeamId: teamId,
                        BidAmount: t.waiver_bid.HasValue
                            ? Convert.ToDecimal(t.waiver_bid.Value)
                            : null
                    )
                );
            }
        }

        return result;
    }

    private static PlayerDto MapPlayer(string playerId, Dictionary<string, SleeperPlayer> players)
    {
        if (players.TryGetValue(playerId, out var p))
        {
            var full = p.full_name ?? $"{p.first_name} {p.last_name}".Trim();
            return new PlayerDto(
                PlayerId: playerId,
                FullName: string.IsNullOrWhiteSpace(full) ? playerId : full,
                Position: p.position ?? "UNK",
                NflTeam: p.team ?? "FA"
            );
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
}
