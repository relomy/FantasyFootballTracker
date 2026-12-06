using System.Globalization;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Providers.Espn;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Tests;

public sealed class EspnProviderTests
{
    private static EspnProvider CreateProvider(
        IEspnClient? client = null,
        IEspnPlayerMapper? mapper = null,
        ILogger<EspnProvider>? logger = null,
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
            mapper ?? new FakeMapper(),
            logger ?? NullLogger<EspnProvider>.Instance
        );
    }

    [Fact]
    public async Task GetLeague_ReturnsLeagueDto_WithPlatformAndSeason()
    {
        var client = new FakeEspnClient(leagueName: "Unit Test League");
        var p = CreateProvider(client: client, season: 2030);

        var league = await p.GetLeagueAsync("12345", CancellationToken.None);

        Assert.NotNull(league);
        Assert.Equal("12345", league.LeagueId);
        Assert.Equal("espn", league.Platform);
        Assert.Equal("nfl", league.Sport);
        Assert.Equal(2030, league.Season);
        Assert.Equal("Unit Test League", league.Name);
    }

    // Slot ids per cwendt94/espn-api POSITION_MAP; OP starts QB/RB/WR/TE per ffmwr's ESPN mapping
    // (see the wiki's 2026-12-05 roster slot evidence). Zero-count slots are not in the lineup.
    [Theory]
    [InlineData("0:1,2:2,4:2,6:1,23:1,16:1,17:0,20:7,21:1", "DEF,QB,RB,TE,WR")]
    [InlineData("7:1,3:1,5:1,17:1,20:6", "K,QB,RB,TE,WR")]
    [InlineData("0:1,10:2,14:2,15:1,18:1,19:1,25:0", "QB")]
    public async Task GetLeague_Surfaces_The_Positions_Its_Lineup_Can_Start(
        string slotCounts,
        string expected
    )
    {
        var p = CreateProvider(client: new FakeEspnClient(lineupSlotCounts: Counts(slotCounts)));

        var league = await p.GetLeagueAsync("12345", CancellationToken.None);

        Assert.NotNull(league?.LineupPositions);
        Assert.Equal(
            expected,
            string.Join(",", league.LineupPositions.Order(StringComparer.Ordinal))
        );
    }

    // 25 ("Rookie") could start any position, so the lineup is unknown rather than guessed. A
    // lineup with every count zero is missing data, not a league that starts nobody.
    [Theory]
    [InlineData("0:1,25:1")]
    [InlineData("0:0,17:0,20:0")]
    public async Task GetLeague_Leaves_Lineup_Positions_Unknown_For_An_Unknown_Slot_Or_No_Slots(
        string slotCounts
    )
    {
        var p = CreateProvider(client: new FakeEspnClient(lineupSlotCounts: Counts(slotCounts)));

        var league = await p.GetLeagueAsync("12345", CancellationToken.None);

        Assert.Null(league?.LineupPositions);
    }

    [Fact]
    public async Task GetLeague_Leaves_Lineup_Positions_Unknown_When_Settings_Fail_To_Load()
    {
        var p = CreateProvider(client: new FakeEspnClient());

        var league = await p.GetLeagueAsync("12345", CancellationToken.None);

        Assert.NotNull(league);
        Assert.Null(league.LineupPositions);
    }

    private static Dictionary<string, int> Counts(string pairs) =>
        pairs
            .Split(',')
            .Select(pair => pair.Split(':'))
            .ToDictionary(kv => kv[0], kv => int.Parse(kv[1], CultureInfo.InvariantCulture));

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
    public async Task GetRosters_Throws_ProviderUnavailable_WhenClientFails()
    {
        // A fetch failure must not read as a loaded-but-empty league (docs/adr/0004).
        var cause = new HttpRequestException("ESPN down");
        var p = CreateProvider(client: new FakeEspnClient(rostersFailure: cause));

        var ex = await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            p.GetRostersAsync("12345", CancellationToken.None)
        );

        Assert.Same(cause, ex.InnerException);
        Assert.Contains("12345", ex.Message);
    }

    [Fact]
    public async Task GetRosters_PropagatesCancellation_Unwrapped()
    {
        var p = CreateProvider(
            client: new FakeEspnClient(rostersFailure: new OperationCanceledException())
        );

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            p.GetRostersAsync("12345", CancellationToken.None)
        );
    }

    [Fact]
    public async Task GetRosters_EmitsPlayersTheMapperResolves_DropsUnmapped()
    {
        var client = new FakeEspnClient(
            rosters: new[]
            {
                new EspnTeamRoster
                {
                    TeamId = "t1",
                    TeamName = "Alpha",
                    Owner = "Owner A",
                    Players = new List<EspnRosterPlayer>
                    {
                        Roster("111"),
                        Roster("222"),
                        Roster("zzz"),
                    },
                },
            }
        );

        var mapper = new FakeMapper(
            new()
            {
                ["111"] = Hit("pA", "Alice Runner"),
                ["222"] = Hit("pB", "Bob Catcher"),
                // "zzz" -> unmapped by default
            }
        );

        var p = CreateProvider(client: client, mapper: mapper);

        var roster = await p.GetRostersAsync("L-1", CancellationToken.None);

        Assert.Equal("L-1", roster.LeagueId);
        var team = Assert.Single(roster.Teams);
        Assert.Equal("t1", team.Team.TeamId);
        Assert.Equal("Alpha", team.Team.Name);
        Assert.Equal("Owner A", team.Team.Owner);

        Assert.Equal(2, team.Players.Count);
        Assert.Contains(team.Players, x => x.PlayerId == "pA" && x.FullName == "Alice Runner");
        Assert.Contains(team.Players, x => x.PlayerId == "pB" && x.FullName == "Bob Catcher");
    }

    [Fact]
    public async Task GetRosters_SurfacesOwnerSwids_AsOwnerIdentityTokens()
    {
        var client = new FakeEspnClient(
            rosters: new[]
            {
                new EspnTeamRoster
                {
                    TeamId = "t1",
                    TeamName = "Alpha",
                    Owner = "Owner A",
                    OwnerSwids = new[] { "{SWID-1}", "{SWID-2}" },
                    Players = { Roster("111") },
                },
            }
        );

        var mapper = new FakeMapper(new() { ["111"] = Hit("pA", "Alice Runner") });
        var p = CreateProvider(client: client, mapper: mapper);

        var roster = await p.GetRostersAsync("L-1", CancellationToken.None);
        var team = Assert.Single(roster.Teams);

        // The team's owner SWIDs are threaded up as its owner identity tokens; no matching here.
        Assert.Equal(new[] { "{SWID-1}", "{SWID-2}" }, team.Team.OwnerIdentityTokens);
    }

    [Fact]
    public async Task GetRosters_ForwardsFullReferenceToMapper()
    {
        var client = new FakeEspnClient(
            rosters: new[]
            {
                new EspnTeamRoster
                {
                    TeamId = "t1",
                    TeamName = "Alpha",
                    Players =
                    {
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

        var mapper = new FakeMapper(new() { ["111"] = Hit("pA", "Alice Runner") });
        var p = CreateProvider(client: client, mapper: mapper);

        await p.GetRostersAsync("L-1", CancellationToken.None);

        // The provider passes the full roster reference (id + name + position + team) through.
        var seen = Assert.Single(mapper.SeenReferences);
        Assert.Equal(new EspnPlayerRef("111", "Alice Runner", "RB", "SF"), seen);
    }

    [Fact]
    public async Task GetRosters_SuppressesDuplicateInternalIdsWithinTeam()
    {
        // Two entries resolve to the same internal id.
        var client = new FakeEspnClient(
            rosters: new[]
            {
                new EspnTeamRoster
                {
                    TeamId = "t1",
                    TeamName = "Alpha",
                    Players = { Roster("111"), Roster("111") },
                },
            }
        );

        var mapper = new FakeMapper(new() { ["111"] = Hit("pA", "Alice Runner") });
        var p = CreateProvider(client: client, mapper: mapper);

        var roster = await p.GetRostersAsync("L-1", CancellationToken.None);
        var team = Assert.Single(roster.Teams);

        Assert.Single(team.Players);
        Assert.Equal("pA", team.Players[0].PlayerId);
    }

    [Fact]
    public async Task GetRosters_PerTeamSummary_AggregatesMapperOutcomes()
    {
        var client = new FakeEspnClient(
            rosters: new[]
            {
                new EspnTeamRoster
                {
                    TeamId = "t1",
                    TeamName = "Alpha",
                    Players = { Roster("111"), Roster("222"), Roster("333"), Roster("444") },
                },
            }
        );

        var mapper = new FakeMapper(
            new()
            {
                ["111"] = Hit("pA", "Alice Runner"),
                ["222"] = FallbackHit("pB", "Bob Catcher", learned: true),
                ["333"] = new EspnMapping(null, EspnMappingOutcome.FallbackMiss),
                ["444"] = new EspnMapping(null, EspnMappingOutcome.Unmapped),
            }
        );

        var logger = new CapturingLogger();
        var p = CreateProvider(client: client, mapper: mapper, logger: logger);

        await p.GetRostersAsync("L-1", CancellationToken.None);

        var summary = Assert.Single(logger.Messages, m => m.Contains("ESPN team t1"));
        // total=4 mapped=2 (crosswalk=1, fallback=1, learned=1) dup=0 unmapped=2 (FallbackMiss + Unmapped)
        Assert.Contains("total=4", summary);
        Assert.Contains("mapped=2", summary);
        Assert.Contains("crosswalk=1", summary);
        Assert.Contains("fallback=1", summary);
        Assert.Contains("learned=1", summary);
        Assert.Contains("dup=0", summary);
        Assert.Contains("unmapped=2", summary);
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
                    new EspnTransaction
                    {
                        Id = "t1",
                        Type = "WAIVER",
                        Status = "EXECUTED",
                    },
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
                    new EspnTransaction
                    {
                        Id = "t1",
                        Type = "WAIVER",
                        Status = "EXECUTED",
                    },
                },
                [2] = new List<EspnTransaction>(), // no activity that period
                [3] = new List<EspnTransaction>
                {
                    new EspnTransaction
                    {
                        Id = "t3",
                        Type = "FREEAGENT",
                        Status = "EXECUTED",
                    },
                },
            }
        );
        var p = CreateProvider(client: client);

        var waivers = await p.GetWaiversAsync("12345", ct: CancellationToken.None);

        // No scoringPeriodId (null) request: full season loop across every period instead.
        Assert.Equal(new List<int?> { 1, 2, 3 }, client.RequestedScoringPeriods);
        Assert.Equal(2, waivers.Count);
    }

    private static EspnRosterPlayer Roster(string espnId) =>
        new()
        {
            EspnId = espnId,
            FullName = $"Player {espnId}",
            Position = "RB",
            ProTeam = "SF",
        };

    private static EspnMapping Hit(string internalId, string name) =>
        new(new PlayerDto(internalId, name, "RB", "SF"), EspnMappingOutcome.CrosswalkHit);

    private static EspnMapping FallbackHit(string internalId, string name, bool learned) =>
        new(new PlayerDto(internalId, name, "RB", "SF"), EspnMappingOutcome.FallbackHit, learned);

    // -------------------- fakes --------------------

    private sealed class CapturingLogger : ILogger<EspnProvider>
    {
        public List<string> Messages { get; } = new();

        IDisposable? ILogger.BeginScope<TState>(TState state) => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Messages.Add(formatter(state, exception));
    }

    private sealed class FakeMapper : IEspnPlayerMapper
    {
        private readonly Dictionary<string, EspnMapping> _byEspnId;

        public FakeMapper(Dictionary<string, EspnMapping>? byEspnId = null) =>
            _byEspnId = byEspnId ?? new();

        public List<EspnPlayerRef> SeenReferences { get; } = new();

        public Task<EspnMapping> Map(EspnPlayerRef reference, CancellationToken ct = default)
        {
            SeenReferences.Add(reference);
            var mapping = _byEspnId.TryGetValue(reference.EspnId, out var r)
                ? r
                : new EspnMapping(null, EspnMappingOutcome.Unmapped);
            return Task.FromResult(mapping);
        }
    }

    private sealed class FakeEspnClient : IEspnClient
    {
        private readonly string _leagueName;
        private readonly IReadOnlyList<EspnTeamRoster> _rosters;
        private readonly EspnStatus? _status;
        private readonly IReadOnlyDictionary<int, List<EspnTransaction>> _transactionsByPeriod;

        private readonly Exception? _rostersFailure;
        private readonly Dictionary<string, int>? _lineupSlotCounts;

        public List<int?> RequestedScoringPeriods { get; } = new();

        public FakeEspnClient(
            string leagueName = "Test League",
            IReadOnlyList<EspnTeamRoster>? rosters = null,
            EspnStatus? status = null,
            IReadOnlyDictionary<int, List<EspnTransaction>>? transactionsByPeriod = null,
            Exception? rostersFailure = null,
            Dictionary<string, int>? lineupSlotCounts = null
        )
        {
            _lineupSlotCounts = lineupSlotCounts;
            _leagueName = leagueName;
            _rosters = rosters ?? [];
            _rostersFailure = rostersFailure;
            _status = status;
            _transactionsByPeriod =
                transactionsByPeriod ?? new Dictionary<int, List<EspnTransaction>>();
        }

        public Task<EspnLeague> GetLeagueAsync(int season, string leagueId, CancellationToken ct) =>
            Task.FromResult(
                new EspnLeague
                {
                    SeasonId = season,
                    Settings = new EspnSettings { Name = _leagueName },
                    Status = _status,
                }
            );

        public Task<EspnLeagueWebsite?> GetLeagueWebsiteAsync(
            int season,
            string leagueId,
            CancellationToken ct
        ) =>
            _lineupSlotCounts is null
                ? throw new HttpRequestException("settings unavailable")
                : Task.FromResult<EspnLeagueWebsite?>(
                    new EspnLeagueWebsite
                    {
                        Settings = new EspnSettings
                        {
                            RosterSettings = new EspnRosterSettings
                            {
                                LineupSlotCounts = _lineupSlotCounts,
                            },
                        },
                    }
                );

        public Task<IReadOnlyList<EspnTeamRoster>> GetRostersAsync(
            int season,
            string leagueId,
            CancellationToken ct
        ) =>
            _rostersFailure is null
                ? Task.FromResult(_rosters)
                : Task.FromException<IReadOnlyList<EspnTeamRoster>>(_rostersFailure);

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
}
