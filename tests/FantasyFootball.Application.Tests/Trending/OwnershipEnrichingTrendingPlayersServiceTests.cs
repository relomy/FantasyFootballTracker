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
        var summaries = new Dictionary<string, OwnershipSummary>
        {
            ["p1"] = Summary("p1", OwnershipAvailability.Owned),
            ["p3"] = Summary("p3", OwnershipAvailability.AvailableInSome),
        };
        var sut = new OwnershipEnrichingTrendingPlayersService(inner, new FakeEnricher(summaries));

        var dto = await sut.GetAsync(new TrendingQuery());

        Assert.Equal(OwnershipAvailability.Owned, dto.Adds.Items[0].Ownership!.Availability);
        Assert.Null(dto.Adds.Items[1].Ownership); // p2 had no summary -> stays Unknown/null
        Assert.Equal(OwnershipAvailability.AvailableInSome, dto.Drops.Items[0].Ownership!.Availability);
    }

    [Fact]
    public async Task Requests_each_distinct_player_id_once()
    {
        var inner = new FakeTrending(
            adds: new[] { Player("p1", 9) },
            drops: new[] { Player("p1", 3) } // same player trending in both sections
        );
        var enricher = new FakeEnricher(new());
        var sut = new OwnershipEnrichingTrendingPlayersService(inner, enricher);

        await sut.GetAsync(new TrendingQuery());

        Assert.Equal(new[] { "p1" }, enricher.LastRequestedIds);
    }

    [Fact]
    public async Task Enricher_failure_returns_the_unenriched_trending_result()
    {
        var inner = new FakeTrending(adds: new[] { Player("p1", 9) }, drops: Array.Empty<TrendingPlayerDto>());
        var sut = new OwnershipEnrichingTrendingPlayersService(inner, new ThrowingEnricher());

        var dto = await sut.GetAsync(new TrendingQuery());

        Assert.Null(dto.Adds.Items[0].Ownership);
        Assert.Equal("p1", dto.Adds.Items[0].Player.PlayerId);
    }

    private static TrendingPlayerDto Player(string id, int count) =>
        new(new PlayerDetail(id, id, "RB", "SF"), count);

    private static OwnershipSummary Summary(string id, OwnershipAvailability availability) =>
        new(
            availability,
            0,
            3,
            0,
            Array.Empty<OwnedLeagueRef>(),
            Array.Empty<LeagueRef>(),
            DateTimeOffset.UnixEpoch
        );

    private sealed class FakeTrending(
        IReadOnlyList<TrendingPlayerDto> adds,
        IReadOnlyList<TrendingPlayerDto> drops
    ) : ITrendingPlayersService
    {
        public Task<TrendingPlayersDto> GetAsync(TrendingQuery query, CancellationToken ct = default) =>
            Task.FromResult(
                new TrendingPlayersDto(
                    query,
                    new TrendingSectionDto("add", 24, 25, adds, DateTimeOffset.UnixEpoch, false, false, false, 0, null),
                    new TrendingSectionDto("drop", 24, 25, drops, DateTimeOffset.UnixEpoch, false, false, false, 0, null)
                )
            );
    }

    private sealed class FakeEnricher(Dictionary<string, OwnershipSummary> summaries)
        : ITrendingOwnershipEnricher
    {
        public string[]? LastRequestedIds { get; private set; }

        public Task<IReadOnlyDictionary<string, OwnershipSummary>> SummarizeAsync(
            IReadOnlyCollection<string> playerIds,
            CancellationToken ct = default
        )
        {
            LastRequestedIds = playerIds.ToArray();
            return Task.FromResult<IReadOnlyDictionary<string, OwnershipSummary>>(summaries);
        }
    }

    private sealed class ThrowingEnricher : ITrendingOwnershipEnricher
    {
        public Task<IReadOnlyDictionary<string, OwnershipSummary>> SummarizeAsync(
            IReadOnlyCollection<string> playerIds,
            CancellationToken ct = default
        ) => throw new InvalidOperationException("enrichment boom");
    }
}
