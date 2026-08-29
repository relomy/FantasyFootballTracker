using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.Trending;
using Xunit;

namespace FantasyFootball.Application.Tests.Trending;

public sealed class OwnershipEnrichingTrendingPlayersServiceTests
{
    [Fact]
    public async Task Attaches_ownership_summary_to_each_hydrated_player()
    {
        var inner = new FakeTrending(
            adds: new[] { Player("p1", 9), Player("p2", 4) },
            drops: new[] { Player("p3", 7) }
        );
        var snapshot = Snapshot();
        var sut = new OwnershipEnrichingTrendingPlayersService(
            inner,
            new FakeSnapshots(snapshot),
            new FixedClock()
        );

        var dto = await sut.GetAsync(new TrendingQuery());

        Assert.Equal(OwnershipAvailability.Owned, dto.Adds.Items[0].Ownership!.Availability);
        Assert.Equal(OwnershipAvailability.Available, dto.Adds.Items[1].Ownership!.Availability);
        Assert.Equal(
            OwnershipAvailability.AvailableInSome,
            dto.Drops.Items[0].Ownership!.Availability
        );
    }

    [Fact]
    public async Task Requests_each_distinct_player_id_once()
    {
        var inner = new FakeTrending(
            adds: new[] { Player("p1", 9) },
            drops: new[] { Player("p1", 3) } // same player trending in both sections
        );
        var snapshots = new FakeSnapshots(Snapshot());
        var sut = new OwnershipEnrichingTrendingPlayersService(inner, snapshots, new FixedClock());

        await sut.GetAsync(new TrendingQuery());

        Assert.Equal(1, snapshots.CaptureCalls);
    }

    [Fact]
    public async Task Enricher_failure_returns_the_unenriched_trending_result()
    {
        var inner = new FakeTrending(
            adds: new[] { Player("p1", 9) },
            drops: Array.Empty<TrendingPlayerDto>()
        );
        var sut = new OwnershipEnrichingTrendingPlayersService(
            inner,
            new ThrowingSnapshots(),
            new FixedClock()
        );

        var dto = await sut.GetAsync(new TrendingQuery());

        Assert.Null(dto.Adds.Items[0].Ownership);
        Assert.Equal("p1", dto.Adds.Items[0].Player.PlayerId);
    }

    private static TrendingPlayerDto Player(string id, int count) =>
        new(new PlayerDetail(id, id, "RB", "SF"), count);

    private static LeagueRosterSnapshot Snapshot()
    {
        var team = new TeamWithPlayersDto(
            new TeamDto("r1", "Team 1", "Owner"),
            new[] { new PlayerDto("p1", "p1", "RB", "SF"), new PlayerDto("p3", "p3", "RB", "SF") }
        );
        var otherTeam = new TeamWithPlayersDto(
            new TeamDto("r2", "Team 2", "Owner"),
            new[] { new PlayerDto("p1", "p1", "RB", "SF") }
        );
        return new LeagueRosterSnapshot(
            new[]
            {
                new LeagueRosterSnapshotLeague(
                    "sleeper",
                    "L1",
                    "League 1",
                    new[] { team },
                    new Dictionary<string, TeamWithPlayersDto> { ["p1"] = team, ["p3"] = team },
                    true
                ),
                new LeagueRosterSnapshotLeague(
                    "sleeper",
                    "L2",
                    "League 2",
                    new[] { otherTeam },
                    new Dictionary<string, TeamWithPlayersDto> { ["p1"] = otherTeam },
                    true
                ),
            }
        );
    }

    private sealed class FakeTrending(
        IReadOnlyList<TrendingPlayerDto> adds,
        IReadOnlyList<TrendingPlayerDto> drops
    ) : ITrendingPlayersService
    {
        public Task<TrendingPlayersDto> GetAsync(
            TrendingQuery query,
            CancellationToken ct = default
        ) =>
            Task.FromResult(
                new TrendingPlayersDto(
                    query,
                    new TrendingSectionDto(
                        "add",
                        24,
                        25,
                        adds,
                        DateTimeOffset.UnixEpoch,
                        false,
                        false,
                        false,
                        0,
                        null
                    ),
                    new TrendingSectionDto(
                        "drop",
                        24,
                        25,
                        drops,
                        DateTimeOffset.UnixEpoch,
                        false,
                        false,
                        false,
                        0,
                        null
                    )
                )
            );
    }

    private sealed class FixedClock : ITrendingClock
    {
        public DateTimeOffset Now => DateTimeOffset.UnixEpoch;
    }

    private sealed class FakeSnapshots(LeagueRosterSnapshot snapshot) : ILeagueRosterSnapshots
    {
        public int CaptureCalls { get; private set; }

        public Task<LeagueRosterSnapshot> CaptureAsync(CancellationToken ct = default)
        {
            CaptureCalls++;
            return Task.FromResult(snapshot);
        }
    }

    private sealed class ThrowingSnapshots : ILeagueRosterSnapshots
    {
        public Task<LeagueRosterSnapshot> CaptureAsync(CancellationToken ct = default) =>
            throw new InvalidOperationException("snapshot boom");
    }
}
