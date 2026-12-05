using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;

namespace FantasyFootball.Application.Tests.Players;

public sealed class RosterInjuriesTests
{
    private static RosterDto Roster() =>
        new(
            "L1",
            [
                new TeamWithPlayersDto(
                    new TeamDto("t1", "Team", "Owner"),
                    [new PlayerDto("p1", "Player One", "RB", "SF")]
                ),
            ]
        );

    [Fact]
    public async Task Cancellation_while_reading_the_catalog_propagates()
    {
        var catalog = new ThrowingCatalog(new OperationCanceledException());

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            RosterInjuries.AttachAsync(Roster(), catalog, CancellationToken.None)
        );
    }

    [Fact]
    public async Task Catalog_failure_returns_the_roster_unchanged()
    {
        var roster = Roster();

        var result = await RosterInjuries.AttachAsync(
            roster,
            new ThrowingCatalog(new InvalidOperationException("down")),
            CancellationToken.None
        );

        Assert.Same(roster, result);
    }

    private sealed class ThrowingCatalog(Exception error) : IPlayersCatalog
    {
        public Task WarmAsync(CancellationToken ct = default) => throw error;

        public Task<PlayersSnapshot> GetSnapshotAsync(CancellationToken ct = default) =>
            Task.FromException<PlayersSnapshot>(error);

        public Task<PlayerDetail?> GetPlayerAsync(
            string playerId,
            CancellationToken ct = default
        ) => throw error;

        public Task<PlayersCatalogStatus> GetStatusAsync(CancellationToken ct = default) =>
            throw error;

        public Task<IReadOnlyList<PlayerLite>> SearchByNameAsync(
            string query,
            int limit = 10,
            CancellationToken ct = default
        ) => throw error;
    }
}
