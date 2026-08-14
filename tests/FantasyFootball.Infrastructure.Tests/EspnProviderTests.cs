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

        var waivers = await p.GetWaiversAsync("12345", ct: CancellationToken.None);

        Assert.NotNull(waivers);
        Assert.Empty(waivers);
    }

    [Fact]
    public async Task GetWaivers_WithWeekFilter_PassesWeekAsScoringPeriodId_NoRemapping()
    {
        var client = new FakeEspnClient(
            transactionsByPeriod: new Dictionary<int, List<EspnTransaction>>
            {
                [5] = new List<EspnTransaction>
                {
                    new EspnTransaction { Id = "t1", Type = "WAIVER", Status = "EXECUTED" },
                },
            }
        );
        var p = CreateProvider(client: client);

        var waivers = await p.GetWaiversAsync("12345", week: 5, ct: CancellationToken.None);

        // Exactly one call, scoped to scoringPeriodId=5 (the caller's raw week value, unmapped).
        Assert.Equal(new List<int?> { 5 }, client.RequestedScoringPeriods);
        Assert.Single(waivers);
        Assert.Equal("claimed", waivers[0].Status);
    }

    [Fact]
    public async Task GetWaivers_WithWeekZero_ReturnsEmptyList_EspnHasNoScoringPeriodZero()
    {
        // ESPN has no scoringPeriodId=0 concept; the request still passes through as-is
        // and the (empty, since nothing is stubbed for period 0) response is a valid 200.
        var client = new FakeEspnClient();
        var p = CreateProvider(client: client);

        var waivers = await p.GetWaiversAsync("12345", week: 0, ct: CancellationToken.None);

        Assert.Equal(new List<int?> { 0 }, client.RequestedScoringPeriods);
        Assert.Empty(waivers);
    }

    [Fact]
    public async Task GetWaivers_WithoutWeekFilter_LoopsAcrossFullSeasonScoringPeriods()
    {
        var client = new FakeEspnClient(
            status: new EspnStatus { FirstScoringPeriod = 1, FinalScoringPeriod = 3 },
            transactionsByPeriod: new Dictionary<int, List<EspnTransaction>>
            {
                [1] = new List<EspnTransaction>
                {
                    new EspnTransaction { Id = "t1", Type = "WAIVER", Status = "EXECUTED" },
                },
                [2] = new List<EspnTransaction>(), // no activity that period
                [3] = new List<EspnTransaction>
                {
                    new EspnTransaction { Id = "t3", Type = "FREEAGENT", Status = "EXECUTED" },
                },
            }
        );
        var p = CreateProvider(client: client);

        var waivers = await p.GetWaiversAsync("12345", ct: CancellationToken.None);

        // No scoringPeriodId (null) request: full season loop across every period instead.
        Assert.Equal(new List<int?> { 1, 2, 3 }, client.RequestedScoringPeriods);
        Assert.Equal(2, waivers.Count);
    }

    [Fact]
    public async Task GetRosters_FallbackLearns_ThenCrosswalkHits()
    {
        // Roster has one unknown ESPN id ("222"); resolver knows the player by name.
        var client = new FakeEspnClient(
            rosters: new[]
            {
                new EspnTeamRoster
                {
                    TeamId = "t1",
                    TeamName = "Alpha",
                    Owner = "Owner A",
                    Players =
                    {
                        new EspnRosterPlayer
                        {
                            EspnId = "222",
                            FullName = "Bob Catcher",
                            Position = "WR",
                            ProTeam = "DAL",
                        },
                    },
                },
            }
        );

        var crosswalk = new FakeCrosswalk(); // starts empty
        var resolver = new FakeResolver(
            new Dictionary<string, PlayerDto>
            {
                ["pB"] = new PlayerDto("pB", "Bob Catcher", "WR", "DAL"),
            }
        );

        var p = CreateProvider(client: client, crosswalk: crosswalk, resolver: resolver);

        // First run: fallback should resolve and "learn" 222->pB
        var roster1 = await p.GetRostersAsync("L-1", CancellationToken.None);
        var team1 = roster1.Teams.Single();
        Assert.Single(team1.Players);
        Assert.Equal("pB", team1.Players[0].PlayerId);

        // Learned mapping should now exist in crosswalk
        Assert.Equal("pB", crosswalk.MapEspnToInternal("222"));

        // Second run: should be crosswalk-only (still maps correctly and remains single)
        var roster2 = await p.GetRostersAsync("L-1", CancellationToken.None);
        var team2 = roster2.Teams.Single();
        Assert.Single(team2.Players);
        Assert.Equal("pB", team2.Players[0].PlayerId);
    }

    [Fact]
    public async Task GetRosters_SuppressesDuplicateInternalIdsWithinTeam()
    {
        // Two entries with the same ESPN id -> same internal id
        var client = new FakeEspnClient(
            rosters: new[]
            {
                new EspnTeamRoster
                {
                    TeamId = "t1",
                    TeamName = "Alpha",
                    Owner = "Owner A",
                    Players =
                    {
                        new EspnRosterPlayer
                        {
                            EspnId = "111",
                            FullName = "Alice Runner",
                            Position = "RB",
                            ProTeam = "SF",
                        },
                        new EspnRosterPlayer
                        {
                            EspnId = "111",
                            FullName = "Alice Runner",
                            Position = "RB",
                            ProTeam = "SF",
                        },
                    },
                },
            }
        );

        var crosswalk = new FakeCrosswalk(new Dictionary<string, string> { ["111"] = "pA" });

        var resolver = new FakeResolver(
            new Dictionary<string, PlayerDto>
            {
                ["pA"] = new PlayerDto("pA", "Alice Runner", "RB", "SF"),
            }
        );

        var p = CreateProvider(client: client, crosswalk: crosswalk, resolver: resolver);

        var roster = await p.GetRostersAsync("L-1", CancellationToken.None);
        var team = roster.Teams.Single();

        // Even though two entries came in, only one PlayerDto should be emitted
        Assert.Single(team.Players);
        Assert.Equal("pA", team.Players[0].PlayerId);
    }

    [Fact]
    public async Task GetRosters_DropsUnmapped_WhenFallbackCannotResolve()
    {
        var client = new FakeEspnClient(
            rosters: new[]
            {
                new EspnTeamRoster
                {
                    TeamId = "t1",
                    TeamName = "Alpha",
                    Owner = "Owner A",
                    Players =
                    {
                        new EspnRosterPlayer
                        {
                            EspnId = "zzz",
                            FullName = "Totally Unknown",
                            Position = "WR",
                            ProTeam = "FA",
                        },
                    },
                },
            }
        );

        var crosswalk = new FakeCrosswalk(); // no mapping for zzz
        var resolver = new FakeResolver(); // knows nobody by name

        var p = CreateProvider(client: client, crosswalk: crosswalk, resolver: resolver);

        var roster = await p.GetRostersAsync("L-1", CancellationToken.None);
        var team = roster.Teams.Single();

        // Unknown stays unmapped and is dropped from output
        Assert.Empty(team.Players);
    }

    // -------------------- fakes --------------------

    private sealed class FakeEspnClient : IEspnClient
    {
        private readonly string _leagueName;
        private readonly IReadOnlyList<EspnTeamRoster> _rosters;
        private readonly EspnStatus? _status;
        private readonly IReadOnlyDictionary<int, List<EspnTransaction>> _transactionsByPeriod;

        public List<int?> RequestedScoringPeriods { get; } = new();

        public FakeEspnClient(
            string leagueName = "Test League",
            IReadOnlyList<EspnTeamRoster>? rosters = null,
            EspnStatus? status = null,
            IReadOnlyDictionary<int, List<EspnTransaction>>? transactionsByPeriod = null
        )
        {
            _leagueName = leagueName;
            _rosters = rosters ?? [];
            _status = status;
            _transactionsByPeriod = transactionsByPeriod ?? new Dictionary<int, List<EspnTransaction>>();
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
                    Status = _status,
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

        public Task<List<EspnTransaction>> GetWaiversAsync(
            int season,
            string leagueId,
            int? scoringPeriodId,
            CancellationToken ct
        )
        {
            RequestedScoringPeriods.Add(scoringPeriodId);
            return Task.FromResult(
                scoringPeriodId is int sp && _transactionsByPeriod.TryGetValue(sp, out var txns)
                    ? txns
                    : new List<EspnTransaction>()
            );
        }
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

        public bool TryLearnEspnToInternal(string espnPlayerId, string internalId)
        {
            if (_map.TryGetValue(espnPlayerId, out var existing))
            {
                return false; // keep first mapping in tests
            }

            _map[espnPlayerId] = internalId;
            return true;
        }
    }

    private sealed class FakeResolver : IPlayerResolver
    {
        private readonly Dictionary<string, PlayerDto> _players;

        public FakeResolver(Dictionary<string, PlayerDto>? players = null) =>
            _players = players ?? new Dictionary<string, PlayerDto>();

        public Task<PlayerDto?> ResolveByInternalId(string playerId, CancellationToken ct = default) =>
            Task.FromResult(_players.TryGetValue(playerId, out var p) ? p : null);

        public Task<PlayerDto?> ResolveByNameAndMeta(
            string fullName,
            string? position = null,
            string? nflTeam = null,
            CancellationToken ct = default
        )
        {
            // Simple name-based fallback for tests; prefer exact, then case-insensitive.
            var match = _players.Values.FirstOrDefault(p =>
                string.Equals(p.FullName, fullName, StringComparison.Ordinal)
                && (
                    position is null
                    || string.Equals(p.Position, position, StringComparison.OrdinalIgnoreCase)
                )
                && (
                    nflTeam is null
                    || string.Equals(p.NflTeam, nflTeam, StringComparison.OrdinalIgnoreCase)
                )
            );

            match ??= _players.Values.FirstOrDefault(p =>
                string.Equals(p.FullName, fullName, StringComparison.OrdinalIgnoreCase)
            );

            return Task.FromResult<PlayerDto?>(match);
        }
    }
}
