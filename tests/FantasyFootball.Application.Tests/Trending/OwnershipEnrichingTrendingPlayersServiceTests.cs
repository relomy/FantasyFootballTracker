using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.Tests.Ownership;
using FantasyFootball.Application.Trending;
using Xunit;

namespace FantasyFootball.Application.Tests.Trending;

public sealed class OwnershipEnrichingTrendingPlayersServiceTests
{
    [Fact]
    public async Task Attaches_each_leagues_League_availability_to_each_hydrated_player()
    {
        var inner = new FakeTrending(
            adds: new[] { Player("p1", 9), Player("p2", 4) },
            drops: new[] { Player("p3", 7) }
        );
        var sut = new OwnershipEnrichingTrendingPlayersService(
            inner,
            new FakeSnapshots(Snapshot())
        );

        var dto = await sut.GetAsync(new TrendingQuery());

        var free = LeagueAvailabilityDto.FreeAgent;
        var owned = LeagueAvailabilityDto.Owned;
        Assert.Equal([("L1", owned, "r1"), ("L2", owned, "r1")], Answers(dto.Adds.Items[0]));
        Assert.Equal([("L1", free, null), ("L2", free, null)], Answers(dto.Adds.Items[1]));
        Assert.Equal([("L1", owned, "r1"), ("L2", free, null)], Answers(dto.Drops.Items[0]));
    }

    private static IEnumerable<(string, LeagueAvailabilityDto, string?)> Answers(
        TrendingPlayerDto item
    ) => item.Ownership!.Select(l => (l.LeagueId, l.LeagueAvailability, l.TeamId));

    [Fact]
    public async Task Requests_each_distinct_player_id_once()
    {
        var inner = new FakeTrending(
            adds: new[] { Player("p1", 9) },
            drops: new[] { Player("p1", 3) } // same player trending in both sections
        );
        var snapshots = new FakeSnapshots(Snapshot());
        var sut = new OwnershipEnrichingTrendingPlayersService(inner, snapshots);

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
        var sut = new OwnershipEnrichingTrendingPlayersService(inner, new ThrowingSnapshots());

        var dto = await sut.GetAsync(new TrendingQuery());

        Assert.Null(dto.Adds.Items[0].Ownership);
        Assert.Equal("p1", dto.Adds.Items[0].Player.PlayerId);
    }

    [Fact]
    public async Task A_failure_while_building_verdicts_returns_the_unenriched_trending_result()
    {
        var inner = new FakeTrending(
            adds: new[] { Player("p1", 9) },
            drops: Array.Empty<TrendingPlayerDto>()
        );
        var sut = new OwnershipEnrichingTrendingPlayersService(inner, new UnreadableSnapshots());

        var dto = await sut.GetAsync(new TrendingQuery());

        Assert.Null(dto.Adds.Items[0].Ownership);
        Assert.Equal("p1", dto.Adds.Items[0].Player.PlayerId);
    }

    private static TrendingPlayerDto Player(string id, int count) =>
        new(new PlayerDetail(id, id, "RB", "SF"), count);

    // Two complete leagues: p1 is rostered in both, p3 in L1 only, p2 in neither.
    private static ILeagueRosterSnapshots Snapshot()
    {
        var team = new TeamWithPlayersDto(
            new TeamDto("r1", "Team 1", "Owner"),
            new[] { new PlayerDto("p1", "p1", "RB", "SF"), new PlayerDto("p3", "p3", "RB", "SF") }
        );
        return new FakeRosterProvider(
            new Dictionary<string, RosterDto>
            {
                ["L1"] = new("L1", new[] { team }),
                ["L2"] = FakeRosterProvider.Roster("L2", "p1"),
            }
        ).Snapshots("L1", "L2");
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

    private sealed class FakeSnapshots(ILeagueRosterSnapshots inner) : ILeagueRosterSnapshots
    {
        public int CaptureCalls { get; private set; }

        public Task<LeagueRosterSnapshot> CaptureAsync(
            IReadOnlyCollection<PlayerPosition> players,
            CancellationToken ct = default
        )
        {
            CaptureCalls++;
            return inner.CaptureAsync(players, ct);
        }
    }

    private sealed class ThrowingSnapshots : ILeagueRosterSnapshots
    {
        public Task<LeagueRosterSnapshot> CaptureAsync(
            IReadOnlyCollection<PlayerPosition> players,
            CancellationToken ct = default
        ) => throw new InvalidOperationException("snapshot boom");
    }

    // Captures, then fails once a verdict is asked of it.
    private sealed class UnreadableSnapshots : ILeagueRosterSnapshots
    {
        public Task<LeagueRosterSnapshot> CaptureAsync(
            IReadOnlyCollection<PlayerPosition> players,
            CancellationToken ct = default
        ) => Task.FromResult(new LeagueRosterSnapshot([null!]));
    }
}
