namespace FantasyFootball.Infrastructure.Providers.Sleeper;

using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using System.Security.Cryptography;
using System.Text;

public sealed class SleeperProvider : IFantasyProvider
{
    public Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default)
    {
        // Deterministic fake league name based on leagueId
        var name = $"Sleeper League {HashTag(leagueId)}";
        var dto = new LeagueDto(
            LeagueId: leagueId,
            Name: name,
            Season: DateTime.UtcNow.Year,
            Platform: "sleeper",
            Sport: "nfl");
        return Task.FromResult<LeagueDto?>(dto);
    }

    public Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default)
    {
        // Fake roster: 2 teams, a few players each
        var teams = new List<TeamWithPlayersDto>
        {
            new(
                new TeamDto("team-1", $"Team {HashTag(leagueId + "-A")}", "Alice"),
                new List<PlayerDto>
                {
                    new("p-101", "Christian McCaffrey", "RB", "SF"),
                    new("p-102", "Justin Jefferson", "WR", "MIN"),
                    new("p-103", "Josh Allen", "QB", "BUF"),
                }
            ),
            new(
                new TeamDto("team-2", $"Team {HashTag(leagueId + "-B")}", "Bob"),
                new List<PlayerDto>
                {
                    new("p-201", "Bijan Robinson", "RB", "ATL"),
                    new("p-202", "CeeDee Lamb", "WR", "DAL"),
                    new("p-203", "Jalen Hurts", "QB", "PHI"),
                }
            )
        };

        var roster = new RosterDto(leagueId, teams);
        return Task.FromResult(roster);
    }

    public Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(string leagueId, CancellationToken ct = default)
    {
        var pool = new List<WaiverEntryDto>
        {
            new(new PlayerDto("w-301", "Puka Nacua", "WR", "LAR"), "available", null, null),
            new(new PlayerDto("w-302", "De'Von Achane", "RB", "MIA"), "available", null, null),
            new(new PlayerDto("w-303", "Sam LaPorta", "TE", "DET"), "claimed", "team-2", 17m)
        };

        return Task.FromResult<IReadOnlyList<WaiverEntryDto>>(pool);
    }

    private static string HashTag(string input)
    {
        // Small deterministic suffix to make fake data look varied
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes.AsSpan(0, 2)); // 4 hex chars
    }
}