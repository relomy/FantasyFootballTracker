using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Providers.Espn;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Tests;

public sealed partial class EspnProviderTests
{
    private static EspnProvider CreateProvider(
        IEspnClient? client = null,
        IEspnPlayerMapper? mapper = null,
        ILogger<EspnProvider>? logger = null,
        int season = 2025,
        EspnActivityCache? activityCache = null,
        IEspnScheduleReader? schedule = null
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
            activityCache ?? new EspnActivityCache(TimeProvider.System),
            new EspnMatchupReader(
                schedule ?? new FakeSchedule(),
                opts,
                NullLogger<EspnMatchupReader>.Instance
            ),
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

    [Theory]
    [InlineData(0, RosterSlot.Starter)]
    [InlineData(2, RosterSlot.Starter)]
    [InlineData(4, RosterSlot.Starter)]
    [InlineData(6, RosterSlot.Starter)]
    [InlineData(16, RosterSlot.Starter)]
    [InlineData(17, RosterSlot.Starter)]
    [InlineData(23, RosterSlot.Starter)]
    [InlineData(20, RosterSlot.Bench)]
    [InlineData(21, RosterSlot.Reserve)]
    [InlineData(22, RosterSlot.Unknown)]
    [InlineData(25, RosterSlot.Unknown)]
    [InlineData(999, RosterSlot.Unknown)]
    [InlineData(null, RosterSlot.Unknown)]
    public async Task GetRosters_Maps_LineupSlotId_To_Slot(int? lineupSlotId, RosterSlot expected)
    {
        var client = new FakeEspnClient(
            rosters: new[]
            {
                new EspnTeamRoster
                {
                    TeamId = "t1",
                    TeamName = "Alpha",
                    Players = { Roster("111", lineupSlotId) },
                },
            }
        );
        var mapper = new FakeMapper(new() { ["111"] = Hit("pA", "Alice Runner") });
        var p = CreateProvider(client: client, mapper: mapper);

        var roster = await p.GetRostersAsync("L-1", CancellationToken.None);

        Assert.Equal(expected, Assert.Single(roster.Teams[0].Players).Slot);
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

    private static EspnRosterPlayer Roster(string espnId, int? lineupSlotId = null) =>
        new()
        {
            LineupSlotId = lineupSlotId,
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

        public Task<EspnMapping> Map(
            EspnPlayerRef reference,
            EspnMappingMode mode,
            CancellationToken ct = default
        ) => Map(reference, ct);
    }

    private sealed partial class FakeEspnClient : IEspnClient
    {
        private readonly string _leagueName;
        private readonly IReadOnlyList<EspnTeamRoster> _rosters;
        private readonly EspnStatus? _status;
        private readonly IReadOnlyDictionary<int, List<EspnTransaction>> _transactionsByPeriod;

        private readonly Exception? _rostersFailure;
        private readonly Dictionary<string, int>? _lineupSlotCounts;
        private readonly bool _website;
        private readonly EspnTeamStub[]? _teams;
        private readonly Exception? _transactionsFailure;

        public int WebsiteCalls { get; private set; }

        public List<int?> RequestedScoringPeriods { get; } = new();

        public FakeEspnClient(
            string leagueName = "Test League",
            IReadOnlyList<EspnTeamRoster>? rosters = null,
            EspnStatus? status = null,
            IReadOnlyDictionary<int, List<EspnTransaction>>? transactionsByPeriod = null,
            Exception? rostersFailure = null,
            Dictionary<string, int>? lineupSlotCounts = null,
            bool website = false,
            EspnTeamStub[]? teams = null,
            Exception? transactionsFailure = null
        )
        {
            _teams = teams;
            _transactionsFailure = transactionsFailure;
            _website = website || lineupSlotCounts is not null || teams is not null;
            _lineupSlotCounts = lineupSlotCounts;
            _leagueName = leagueName;
            _rosters = rosters ?? [];
            _rostersFailure = rostersFailure;
            _status = status;
            _transactionsByPeriod =
                transactionsByPeriod ?? new Dictionary<int, List<EspnTransaction>>();
        }

        public Task<IReadOnlyList<EspnPoolPlayer>> GetFreeAgentsAndWaiversAsync(
            int season,
            string leagueId,
            CancellationToken ct
        ) => throw new NotSupportedException();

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
        )
        {
            WebsiteCalls++;
            if (!_website)
                throw new HttpRequestException("settings unavailable");
            return Task.FromResult<EspnLeagueWebsite?>(
                new EspnLeagueWebsite
                {
                    Teams = _teams,
                    Settings = new EspnSettings
                    {
                        RosterSettings = new EspnRosterSettings
                        {
                            LineupSlotCounts = _lineupSlotCounts,
                        },
                    },
                }
            );
        }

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
            if (_transactionsFailure is not null)
                return Task.FromException<List<EspnTransaction>>(_transactionsFailure);
            return Task.FromResult(
                scoringPeriodId is int sp && _transactionsByPeriod.TryGetValue(sp, out var txns)
                    ? txns
                    : new List<EspnTransaction>()
            );
        }
    }
}
