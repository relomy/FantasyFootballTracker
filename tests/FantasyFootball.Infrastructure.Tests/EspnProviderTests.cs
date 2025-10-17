using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Providers.Espn;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

public sealed class EspnProviderTests
{
    private static EspnProvider CreateProvider(
        IEspnClient? client = null,
        IPlayerIdCrosswalk? crosswalk = null,
        IPlayerResolver? resolver = null,
        int season = 2025
    )
    {
        var opts = Options.Create(
            new EspnOptions
            {
                Enabled = true,
                Season = season,
                EspnS2 = "test_s2",
                Swid = "{TEST-SWID}",
            }
        );

        return new EspnProvider(
            client ?? new FakeEspnClient(),
            opts,
            crosswalk ?? new FakeCrosswalk(),
            resolver ?? new FakeResolver(),
            NullLogger<EspnProvider>.Instance
        );
    }

    [Fact]
    public async Task GetLeague_ReturnsLeagueDto_WithPlatformAndSeason()
    {
        var client = new FakeEspnClient(
            leagueName: "Unit Test League",
            rosters: new[]
            {
                new EspnTeamRoster
                {
                    TeamId = "t1",
                    TeamName = "Alpha",
                    Owner = "Owner A",
                    // EspnProvider now consumes real roster players (not a test-only PlayerIds shortcut)
                    Players =
                    [
                        new EspnRosterPlayer
                        {
                            EspnId = "111",
                            FullName = "Player 111",
                            Position = "RB",
                            ProTeam = "SF",
                        },
                        new EspnRosterPlayer
                        {
                            EspnId = "222",
                            FullName = "Player 222",
                            Position = "WR",
                            ProTeam = "DAL",
                        },
                        new EspnRosterPlayer { EspnId = "zzz", FullName = "Unknown" },
                    ],
                },
            }
        );

        var p = CreateProvider(client: client, season: 2030);

        var league = await p.GetLeagueAsync("12345", CancellationToken.None);

        Assert.NotNull(league);
        Assert.Equal("12345", league!.LeagueId);
        Assert.Equal("espn", league.Platform);
        Assert.Equal("nfl", league.Sport);
        Assert.Equal(2030, league.Season);
        Assert.Equal("Unit Test League", league.Name);
    }

    [Fact]
    public async Task GetRosters_ReturnsEmptyTeams_WhenClientReturnsNone()
    {
        var client = new FakeEspnClient(rosters: []);
        var p = CreateProvider(client: client);

        var roster = await p.GetRostersAsync("12345", CancellationToken.None);

        Assert.NotNull(roster);
        Assert.Equal("12345", roster.LeagueId);
        Assert.Empty(roster.Teams);
    }

    [Fact]
    public async Task GetRosters_MapsPlayers_UsingCrosswalkAndResolver()
    {
        var client = new FakeEspnClient(
            rosters: new[]
            {
                new EspnTeamRoster
                {
                    TeamId = "t1",
                    TeamName = "Alpha",
                    Owner = "Owner A",
                    // EspnProvider iterates real Players now
                    Players = new List<EspnRosterPlayer>
                    {
                        new EspnRosterPlayer
                        {
                            EspnId = "111",
                            FullName = "Player 111",
                            Position = "RB",
                            ProTeam = "SF",
                        },
                        new EspnRosterPlayer
                        {
                            EspnId = "222",
                            FullName = "Player 222",
                            Position = "WR",
                            ProTeam = "DAL",
                        },
                        new EspnRosterPlayer
                        {
                            EspnId = "zzz",
                            FullName = "Unknown",
                            Position = "UNK",
                            ProTeam = "FA",
                        },
                    },
                },
            }
        );

        // Crosswalk maps ESPN -> internal ids
        var crosswalk = new FakeCrosswalk(
            new Dictionary<string, string>
            {
                ["111"] = "pA",
                ["222"] = "pB",
                // "zzz" intentionally missing
            }
        );

        // Resolver maps internal id -> PlayerDto
        var resolver = new FakeResolver(
            new Dictionary<string, PlayerDto>
            {
                ["pA"] = new PlayerDto("pA", "Alice Runner", "RB", "SF"),
                ["pB"] = new PlayerDto("pB", "Bob Catcher", "WR", "DAL"),
            }
        );

        var p = CreateProvider(client: client, crosswalk: crosswalk, resolver: resolver);

        var roster = await p.GetRostersAsync("L-1", CancellationToken.None);

        Assert.Equal("L-1", roster.LeagueId);
        Assert.Single(roster.Teams);

        var team = roster.Teams[0];
        Assert.Equal("t1", team.Team.TeamId);
        Assert.Equal("Alpha", team.Team.Name);
        Assert.Equal("Owner A", team.Team.Owner);

        // Only two players should map (unknown ESPN id "zzz" is dropped)
        Assert.Equal(2, team.Players.Count);
        Assert.Contains(team.Players, p => p.PlayerId == "pA" && p.FullName == "Alice Runner");
        Assert.Contains(team.Players, p => p.PlayerId == "pB" && p.FullName == "Bob Catcher");
    }

    [Fact]
    public async Task GetWaivers_ReturnsEmptyList()
    {
        var p = CreateProvider();

        var waivers = await p.GetWaiversAsync("12345", CancellationToken.None);

        Assert.NotNull(waivers);
        Assert.Empty(waivers);
    }

    // -------------------- fakes --------------------

    private sealed class FakeEspnClient : IEspnClient
    {
        private readonly string _leagueName;
        private readonly IReadOnlyList<EspnTeamRoster> _rosters;

        public FakeEspnClient(
            string leagueName = "Test League",
            IReadOnlyList<EspnTeamRoster>? rosters = null
        )
        {
            _leagueName = leagueName;
            _rosters = rosters ?? [];
        }

        public Task<EspnLeague> GetLeagueAsync(int season, string leagueId, CancellationToken ct) =>
            // EspnLeague.Name is derived/read-only; set Settings.Name instead.
            // Also avoid assigning string -> int on Id.
            Task.FromResult(
                new EspnLeague
                {
                    // Id is not used by EspnProvider; if you want a value, you can parse:
                    // Id = int.TryParse(leagueId, out var lid) ? lid : 0,
                    SeasonId = season,
                    Settings = new EspnSettings { Name = _leagueName },
                }
            );

        public Task<EspnLeagueWebsite?> GetLeagueWebsiteAsync(
            int season,
            string leagueId,
            CancellationToken ct
        ) => throw new NotImplementedException();

        public Task<IReadOnlyList<EspnTeamRoster>> GetRostersAsync(
            int season,
            string leagueId,
            CancellationToken ct
        ) => Task.FromResult(_rosters);

        public Task<IReadOnlyList<EspnWaiver>> GetWaiversAsync(
            int season,
            string leagueId,
            CancellationToken ct
        ) => Task.FromResult<IReadOnlyList<EspnWaiver>>([]);
    }

    private sealed class FakeCrosswalk : IPlayerIdCrosswalk
    {
        private readonly Dictionary<string, string> _map;

        public FakeCrosswalk(Dictionary<string, string>? map = null) =>
            _map = map ?? new Dictionary<string, string>();

        public string? MapEspnToInternal(string espnPlayerId) =>
            _map.TryGetValue(espnPlayerId, out var v) ? v : null;

        public IReadOnlyList<string> MapEspnToInternal(IEnumerable<string> espnPlayerIds) =>
            espnPlayerIds
                .Select(MapEspnToInternal)
                .Where(id => id is not null)!
                .Cast<string>()
                .ToArray();
    }

    private sealed class FakeResolver : IPlayerResolver
    {
        private readonly Dictionary<string, PlayerDto> _players;

        public FakeResolver(Dictionary<string, PlayerDto>? players = null) =>
            _players = players ?? new Dictionary<string, PlayerDto>();

        public PlayerDto? ResolveByInternalId(string playerId) =>
            _players.TryGetValue(playerId, out var p) ? p : null;

        public Task<PlayerDto?> ResolveByNameAndMeta(
            string fullName,
            string? position = null,
            string? nflTeam = null,
            CancellationToken ct = default
        ) => throw new NotImplementedException();
    }
}
