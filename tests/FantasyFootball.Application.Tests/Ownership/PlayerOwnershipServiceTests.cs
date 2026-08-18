using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.Services;
using Microsoft.Extensions.Options;
using Xunit;

namespace FantasyFootball.Application.Tests.Ownership;

public sealed class PlayerOwnershipServiceTests
{
    private const string PlayerId = "4046"; // use any consistent id
    private const string PlayerName = "Sam LaPorta";

    [Fact]
    public async Task GetOwnershipAsync_Aggregates_across_multiple_leagues()
    {
        // Arrange: leagues config (two sleeper leagues)
        var leagues = new LeaguesOptions
        {
            ["sleeper"] = new List<string> { "L1", "L2" },
        };

        var leaguesOptions = Options.Create(leagues);

        // Catalog snapshot for player name
        var snapshot = new PlayersSnapshot(
            new Dictionary<string, PlayerDetail>
            {
                [PlayerId] = new(PlayerId, PlayerName, "TE", "DET"),
            }
        );
        var catalog = new FakeCatalog(snapshot);

        // Fake provider: player owned in L1 (team r9), free agent in L2
        var provider = new FakeProvider(
            new Dictionary<string, RosterDto>
            {
                ["L1"] = new RosterDto(
                    "L1",
                    new List<TeamWithPlayersDto>
                    {
                        new(
                            new TeamDto("r9", "Team 9", "ExampleOwner9"),
                            new List<PlayerDto> { new(PlayerId, PlayerName, "TE", "DET") }
                        ),
                    }
                ),
                ["L2"] = new RosterDto("L2", new List<TeamWithPlayersDto>()), // empty → FA
            },
            new Dictionary<string, string> { ["L1"] = "League One", ["L2"] = "League Two" }
        );

        // Resolver → always returns our fake provider for "sleeper"
        var resolver = new FakeResolver(provider);

        // SUT
        var sut = new PlayerOwnershipService(resolver, catalog, leaguesOptions);

        // Act
        var dto = await sut.GetOwnershipAsync(PlayerId, CancellationToken.None);

        // Assert: full name comes from catalog
        Assert.Equal(PlayerId, dto.PlayerId);
        Assert.Equal(PlayerName, dto.FullName);

        // Two entries (one per league)
        Assert.Equal(2, dto.Ownerships.Count);

        var l1 = dto.Ownerships.Single(o => o.LeagueId == "L1");
        Assert.Equal("sleeper", l1.Provider);
        Assert.Equal("League One", l1.LeagueName);
        Assert.Equal("r9", l1.TeamId);
        Assert.Equal("Team 9", l1.TeamName);
        Assert.Equal("ExampleOwner9", l1.OwnerName);

        var l2 = dto.Ownerships.Single(o => o.LeagueId == "L2");
        Assert.Equal("sleeper", l2.Provider);
        Assert.Equal("League Two", l2.LeagueName);
        Assert.Null(l2.TeamId); // free agent
        Assert.Null(l2.TeamName);
        Assert.Null(l2.OwnerName);
    }

    [Fact]
    public async Task GetOwnershipAsync_NotFound_WithUnmappedRemainder_FlagsIncomplete_NotAsserted()
    {
        var leagues = new LeaguesOptions { ["sleeper"] = new List<string> { "L1" } };
        var snapshot = new PlayersSnapshot(
            new Dictionary<string, PlayerDetail>
            {
                [PlayerId] = new(PlayerId, PlayerName, "TE", "DET"),
            }
        );

        // Player is in no team's roster, but 2 references in this league could not be mapped.
        // The service must not assert "not owned" — the player may be one of the dropped references.
        var provider = new FakeProvider(
            new Dictionary<string, RosterDto>
            {
                ["L1"] = new RosterDto("L1", new List<TeamWithPlayersDto>(), UnmappedRemainder: 2),
            }
        );

        var sut = new PlayerOwnershipService(
            new FakeResolver(provider),
            new FakeCatalog(snapshot),
            Options.Create(leagues)
        );

        var dto = await sut.GetOwnershipAsync(PlayerId, CancellationToken.None);

        var l1 = dto.Ownerships.Single(o => o.LeagueId == "L1");
        Assert.Null(l1.TeamId); // still not attributed to a team
        Assert.True(l1.DataIncomplete); // but flagged: not a trustworthy "not owned"
    }

    [Fact]
    public async Task GetOwnershipAsync_NotFound_FullyMapped_IsNotFlaggedIncomplete()
    {
        var leagues = new LeaguesOptions { ["sleeper"] = new List<string> { "L1" } };
        var snapshot = new PlayersSnapshot(
            new Dictionary<string, PlayerDetail>
            {
                [PlayerId] = new(PlayerId, PlayerName, "TE", "DET"),
            }
        );

        // Fully mapped league (no remainder): a genuine, trustworthy "not owned".
        var provider = new FakeProvider(
            new Dictionary<string, RosterDto>
            {
                ["L1"] = new RosterDto("L1", new List<TeamWithPlayersDto>(), UnmappedRemainder: 0),
            }
        );

        var sut = new PlayerOwnershipService(
            new FakeResolver(provider),
            new FakeCatalog(snapshot),
            Options.Create(leagues)
        );

        var dto = await sut.GetOwnershipAsync(PlayerId, CancellationToken.None);

        var l1 = dto.Ownerships.Single(o => o.LeagueId == "L1");
        Assert.Null(l1.TeamId);
        Assert.False(l1.DataIncomplete);
    }

    // ----- fakes -----

    private sealed class FakeResolver(IFantasyProvider provider) : IProviderResolver
    {
        private readonly IFantasyProvider _provider = provider;

        public IFantasyProvider Resolve(string provider) =>
            provider.Trim().ToLowerInvariant() == "sleeper"
                ? _provider
                : throw new ArgumentException(
                    "test hard-coded to support sleeper only",
                    nameof(provider)
                );
    }

    private sealed class FakeProvider : IFantasyProvider
    {
        private readonly Dictionary<string, RosterDto> _rosters;
        private readonly Dictionary<string, string> _leagueNames;

        public FakeProvider(
            Dictionary<string, RosterDto> rosters,
            Dictionary<string, string>? leagueNames = null
        )
        {
            _rosters = rosters;
            _leagueNames = leagueNames ?? new();
        }

        public Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default)
        {
            var name = _leagueNames.TryGetValue(leagueId, out var n) ? n : "N/A";
            return Task.FromResult<LeagueDto?>(
                new LeagueDto(leagueId, name, 2025, "sleeper", "nfl")
            );
        }

        public Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default) =>
            Task.FromResult(
                _rosters.TryGetValue(leagueId, out var r)
                    ? r
                    : new RosterDto(
                        leagueId,
                        new List<TeamWithPlayersDto>() as IReadOnlyList<TeamWithPlayersDto>
                    )
            );

        public Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
            string leagueId,
            int? week = null,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyList<WaiverEntryDto>>(new List<WaiverEntryDto>());
    }

    private sealed class FakeCatalog : IPlayersCatalog
    {
        private readonly PlayersSnapshot _snapshot;

        public FakeCatalog(PlayersSnapshot snapshot) => _snapshot = snapshot;

        public Task<PlayersSnapshot> GetSnapshotAsync(CancellationToken ct = default) =>
            Task.FromResult(_snapshot);

        public Task<PlayerDetail?> GetPlayerAsync(
            string playerId,
            CancellationToken ct = default
        ) => Task.FromResult(_snapshot.TryGetDetail(playerId, out var d) ? d : null);

        public Task WarmAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task<PlayersCatalogStatus> GetStatusAsync(CancellationToken ct = default) =>
            Task.FromResult(new PlayersCatalogStatus(null, null, _snapshot.Count));

        public Task<IReadOnlyList<PlayerLite>> SearchByNameAsync(
            string query,
            int limit = 10,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyList<PlayerLite>>(new List<PlayerLite>());
    }
}
