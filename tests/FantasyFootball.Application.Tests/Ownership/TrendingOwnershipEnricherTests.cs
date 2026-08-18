using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Trending;
using Microsoft.Extensions.Options;
using Xunit;

namespace FantasyFootball.Application.Tests.Ownership;

public sealed class TrendingOwnershipEnricherTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 8, 17, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Owned_in_some_but_not_all_configured_leagues()
    {
        // p1 rostered in L1 only; L2 is a clean "not owned".
        var provider = new FakeProvider(
            new()
            {
                ["L1"] = Roster("L1", ("r9", "Team 9", "p1")),
                ["L2"] = Roster("L2"),
            }
        );
        var sut = Build(provider, ("sleeper", "L1", "L2"));

        var map = await sut.SummarizeAsync(new[] { "p1" });

        var s = map["p1"];
        Assert.Equal(OwnershipAvailability.AvailableInSome, s.Availability);
        Assert.Equal(1, s.OwnedLeagues);
        Assert.Equal(2, s.CheckedLeagues);
        Assert.Equal(0, s.UnavailableLeagues);
        Assert.Equal(Now, s.AsOfUtc);
        var owned = Assert.Single(s.OwnedIn);
        Assert.Equal("L1", owned.LeagueId);
        Assert.Equal("Team 9", owned.TeamName);
        var free = Assert.Single(s.AvailableIn); // L2, where the player is a free agent
        Assert.Equal("L2", free.LeagueId);
    }

    [Fact]
    public async Task Available_when_owned_in_zero_leagues()
    {
        var provider = new FakeProvider(
            new() { ["L1"] = Roster("L1"), ["L2"] = Roster("L2") }
        );
        var sut = Build(provider, ("sleeper", "L1", "L2"));

        var s = (await sut.SummarizeAsync(new[] { "p1" }))["p1"];

        Assert.Equal(OwnershipAvailability.Available, s.Availability);
        Assert.Equal(0, s.OwnedLeagues);
        Assert.Equal(2, s.CheckedLeagues);
        Assert.Empty(s.OwnedIn);
    }

    [Fact]
    public async Task Owned_when_rostered_in_every_checked_league()
    {
        var provider = new FakeProvider(
            new()
            {
                ["L1"] = Roster("L1", ("r1", "Team 1", "p1")),
                ["L2"] = Roster("L2", ("r2", "Team 2", "p1")),
            }
        );
        var sut = Build(provider, ("sleeper", "L1", "L2"));

        var s = (await sut.SummarizeAsync(new[] { "p1" }))["p1"];

        Assert.Equal(OwnershipAvailability.Owned, s.Availability);
        Assert.Equal(2, s.OwnedLeagues);
        Assert.Equal(2, s.OwnedIn.Count);
    }

    [Fact]
    public async Task One_league_failure_does_not_hide_the_others()
    {
        // L2 throws; L1 succeeds with p1 owned. Result must reflect L1 and flag L2 unavailable.
        var provider = new FakeProvider(
            new() { ["L1"] = Roster("L1", ("r1", "Team 1", "p1")) },
            failing: new() { "L2" }
        );
        var sut = Build(provider, ("sleeper", "L1", "L2"));

        var s = (await sut.SummarizeAsync(new[] { "p1" }))["p1"];

        // Owned in the only checked league, but 1 league is unverified -> not a full "Owned".
        Assert.Equal(OwnershipAvailability.AvailableInSome, s.Availability);
        Assert.Equal(1, s.OwnedLeagues);
        Assert.Equal(1, s.CheckedLeagues);
        Assert.Equal(1, s.UnavailableLeagues);
    }

    [Fact]
    public async Task All_leagues_failing_yields_unknown_with_null_freshness()
    {
        var provider = new FakeProvider(new(), failing: new() { "L1", "L2" });
        var sut = Build(provider, ("sleeper", "L1", "L2"));

        var s = (await sut.SummarizeAsync(new[] { "p1" }))["p1"];

        Assert.Equal(OwnershipAvailability.Unknown, s.Availability);
        Assert.Equal(0, s.CheckedLeagues);
        Assert.Equal(2, s.UnavailableLeagues);
        Assert.Null(s.AsOfUtc);
    }

    [Fact]
    public async Task Absent_player_in_league_with_unmapped_remainder_is_indeterminate_not_available()
    {
        // L1: p1 owned (definitive). L2: p1 absent but roster has an unmapped remainder,
        // so "not owned" is untrustworthy -> L2 is indeterminate for p1, not a clean available.
        var provider = new FakeProvider(
            new()
            {
                ["L1"] = Roster("L1", ("r1", "Team 1", "p1")),
                ["L2"] = new RosterDto("L2", new List<TeamWithPlayersDto>(), UnmappedRemainder: 3),
            }
        );
        var sut = Build(provider, ("sleeper", "L1", "L2"));

        var s = (await sut.SummarizeAsync(new[] { "p1" }))["p1"];

        // Owned in the only checked league, but L2 is indeterminate -> not a full "Owned".
        Assert.Equal(OwnershipAvailability.AvailableInSome, s.Availability);
        Assert.Equal(1, s.OwnedLeagues);
        Assert.Equal(1, s.CheckedLeagues);
        Assert.Equal(1, s.UnavailableLeagues); // L2 indeterminate
    }

    [Fact]
    public async Task Fetches_each_league_roster_once_regardless_of_player_count()
    {
        var provider = new FakeProvider(
            new()
            {
                ["L1"] = Roster("L1", ("r1", "Team 1", "p1")),
                ["L2"] = Roster("L2", ("r2", "Team 2", "p2")),
            }
        );
        var sut = Build(provider, ("sleeper", "L1", "L2"));

        await sut.SummarizeAsync(new[] { "p1", "p2", "p3", "p4", "p5" });

        // 2 leagues, 5 players -> still exactly one roster fetch per league.
        Assert.Equal(2, provider.RosterCalls);
    }

    // ----- helpers -----

    private static TrendingOwnershipEnricher Build(
        FakeProvider provider,
        (string Provider, string L1, string L2) config
    )
    {
        var leagues = new LeaguesOptions
        {
            [config.Provider] = new List<string> { config.L1, config.L2 },
        };
        return new TrendingOwnershipEnricher(
            new FakeResolver(provider),
            Options.Create(leagues),
            new FixedClock(Now)
        );
    }

    private static RosterDto Roster(string leagueId, params (string TeamId, string TeamName, string PlayerId)[] owned)
    {
        var teams = owned
            .Select(o => new TeamWithPlayersDto(
                new TeamDto(o.TeamId, o.TeamName, o.TeamName + " owner"),
                new List<PlayerDto> { new(o.PlayerId, o.PlayerId, "RB", "SF") }
            ))
            .ToList();
        return new RosterDto(leagueId, teams);
    }

    private sealed class FixedClock(DateTimeOffset now) : ITrendingClock
    {
        public DateTimeOffset Now { get; } = now;
    }

    private sealed class FakeResolver(IFantasyProvider provider) : IProviderResolver
    {
        public IFantasyProvider Resolve(string provider) =>
            provider.Trim().ToLowerInvariant() == "sleeper"
                ? _provider
                : throw new ArgumentException("sleeper only", nameof(provider));

        private readonly IFantasyProvider _provider = provider;
    }

    private sealed class FakeProvider(
        Dictionary<string, RosterDto> rosters,
        HashSet<string>? failing = null
    ) : IFantasyProvider
    {
        private readonly Dictionary<string, RosterDto> _rosters = rosters;
        private readonly HashSet<string> _failing = failing ?? new();
        private int _rosterCalls;

        public int RosterCalls => _rosterCalls;

        public Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default) =>
            _failing.Contains(leagueId)
                ? throw new InvalidOperationException("league down")
                : Task.FromResult<LeagueDto?>(
                    new LeagueDto(leagueId, "League " + leagueId, 2025, "sleeper", "nfl")
                );

        public Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default)
        {
            Interlocked.Increment(ref _rosterCalls);
            if (_failing.Contains(leagueId))
                throw new InvalidOperationException("roster down");
            return Task.FromResult(
                _rosters.TryGetValue(leagueId, out var r)
                    ? r
                    : new RosterDto(leagueId, new List<TeamWithPlayersDto>())
            );
        }

        public Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
            string leagueId,
            int? week = null,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyList<WaiverEntryDto>>(new List<WaiverEntryDto>());
    }
}
