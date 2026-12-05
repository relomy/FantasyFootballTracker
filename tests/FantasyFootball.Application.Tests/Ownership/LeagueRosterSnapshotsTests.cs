using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Application.Ownership;
using Microsoft.Extensions.Options;
using Xunit;

namespace FantasyFootball.Application.Tests.Ownership;

public sealed class LeagueRosterSnapshotsTests
{
    [Fact]
    public async Task Captures_configured_leagues_in_parallel_and_indexes_players()
    {
        var provider = new FakeProvider(
            new Dictionary<string, RosterDto>
            {
                ["L1"] = Roster("L1", "p1"),
                ["L2"] = Roster("L2", "p2"),
            },
            delay: TimeSpan.FromMilliseconds(25)
        );
        var sut = Build(
            provider,
            new LeaguesOptions
            {
                ["sleeper"] = new() { "L1", "L2" },
            }
        );

        var snapshot = await sut.CaptureAsync();

        Assert.Equal(2, provider.RosterCalls);
        Assert.Equal(2, snapshot.Leagues.Count);
        Assert.Equal("p1", snapshot.Leagues.Single(l => l.LeagueId == "L1").Owners.Single().Key);
        Assert.True(provider.MaximumConcurrentRosterCalls > 1);
    }

    [Fact]
    public async Task Skips_unknown_providers_and_falls_back_to_configured_league_id()
    {
        var provider = new FakeProvider(
            new Dictionary<string, RosterDto> { ["L1"] = Roster("L1") }
        );
        var options = new LeaguesOptions
        {
            ["missing"] = new() { "bad" },
            ["sleeper"] = new() { "L1" },
        };
        var snapshot = await Build(provider, options).CaptureAsync();

        var league = Assert.Single(snapshot.Leagues);
        Assert.Equal("L1", league.LeagueName);
        Assert.Equal(1, provider.RosterCalls);
    }

    [Fact]
    public async Task Carries_unmapped_remainder_as_incomplete_but_empty_roster_as_complete()
    {
        var provider = new FakeProvider(
            new Dictionary<string, RosterDto>
            {
                ["incomplete"] = new("incomplete", Array.Empty<TeamWithPlayersDto>(), 2),
                ["empty"] = new("empty", Array.Empty<TeamWithPlayersDto>()),
            }
        );
        var snapshot = await Build(
                provider,
                new LeaguesOptions
                {
                    ["sleeper"] = new() { "incomplete", "empty" },
                }
            )
            .CaptureAsync();

        Assert.False(snapshot.Leagues.Single(l => l.LeagueId == "incomplete").DataComplete);
        Assert.True(snapshot.Leagues.Single(l => l.LeagueId == "empty").DataComplete);
    }

    [Fact]
    public async Task Provider_failure_is_unavailable_and_excluded_from_checked_leagues()
    {
        // docs/adr/0004: a failed fetch throws, so it can never read as an empty, complete league.
        var provider = new FakeProvider(
            new Dictionary<string, RosterDto> { ["ok"] = Roster("ok", "someone-else") },
            failing: new HashSet<string> { "down" }
        );
        var snapshot = await Build(
                provider,
                new LeaguesOptions
                {
                    ["sleeper"] = new() { "ok", "down" },
                }
            )
            .CaptureAsync();

        Assert.False(snapshot.Leagues.Single(l => l.LeagueId == "down").DataAvailable);

        var summary = OwnershipSummaryAggregator.Summarize(
            snapshot,
            new[] { "p1" },
            DateTimeOffset.UnixEpoch
        )["p1"];
        Assert.Equal(1, summary.CheckedLeagues);
        Assert.Equal(1, summary.UnavailableLeagues);
    }

    private static LeagueRosterSnapshots Build(FakeProvider provider, LeaguesOptions options) =>
        new(new FakeResolver(provider), Options.Create(options));

    private static RosterDto Roster(string leagueId, string playerId = "p1") =>
        new(
            leagueId,
            new[]
            {
                new TeamWithPlayersDto(
                    new TeamDto("r1", "Team 1", "Owner"),
                    new[] { new PlayerDto(playerId, playerId, "RB", "SF") }
                ),
            }
        );

    private sealed class FakeResolver(IFantasyProvider provider) : IProviderResolver
    {
        public IFantasyProvider Resolve(string providerName) =>
            providerName == "sleeper" ? provider : throw new ArgumentException("unknown provider");
    }

    private sealed class FakeProvider(
        Dictionary<string, RosterDto> rosters,
        TimeSpan? delay = null,
        IReadOnlySet<string>? failing = null
    ) : IFantasyProvider
    {
        private int _activeRosterCalls;
        private readonly TimeSpan _delay = delay ?? TimeSpan.Zero;

        public int RosterCalls { get; private set; }
        public int MaximumConcurrentRosterCalls { get; private set; }

        public async Task<LeagueDto?> GetLeagueAsync(
            string leagueId,
            CancellationToken ct = default
        )
        {
            if (_delay > TimeSpan.Zero)
                await Task.Delay(_delay, ct);
            return null;
        }

        public async Task<RosterDto> GetRostersAsync(
            string leagueId,
            CancellationToken ct = default
        )
        {
            RosterCalls++;
            var active = Interlocked.Increment(ref _activeRosterCalls);
            MaximumConcurrentRosterCalls = Math.Max(MaximumConcurrentRosterCalls, active);
            try
            {
                if (_delay > TimeSpan.Zero)
                    await Task.Delay(_delay, ct);
                if (failing?.Contains(leagueId) == true)
                    throw new ProviderUnavailableException($"sleeper league {leagueId} failed");
                return rosters[leagueId];
            }
            finally
            {
                Interlocked.Decrement(ref _activeRosterCalls);
            }
        }

        public Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
            string leagueId,
            int? week = null,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyList<WaiverEntryDto>>(Array.Empty<WaiverEntryDto>());
    }
}
