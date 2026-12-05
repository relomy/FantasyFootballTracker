using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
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

        var sut = BuildSut(leagues, ("sleeper", provider));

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
        Assert.False(l1.OwnedByMe); // no identity configured

        var l2 = dto.Ownerships.Single(o => o.LeagueId == "L2");
        Assert.Equal("sleeper", l2.Provider);
        Assert.Equal("League Two", l2.LeagueName);
        Assert.Null(l2.TeamId); // free agent
        Assert.Null(l2.TeamName);
        Assert.Null(l2.OwnerName);
        Assert.False(l2.OwnedByMe);
        Assert.Empty(l2.OwnerIdentityTokens);
    }

    [Fact]
    public async Task OwnedByMe_false_when_no_identity_configured()
    {
        var leagues = new LeaguesOptions { ["sleeper"] = new() { "L1" } };
        var provider = OwnedByTeam("L1", tokens: new[] { "u1", "token_b" });

        var sut = BuildSut(leagues, ("sleeper", provider)); // no identity configured

        var entry = Single(await sut.GetOwnershipAsync(PlayerId));

        Assert.False(entry.OwnedByMe);
        // Tokens are still surfaced so downstream tooling can reason about ownership.
        Assert.Equal(new[] { "u1", "token_b" }, entry.OwnerIdentityTokens);
    }

    [Fact]
    public async Task OwnedByMe_true_when_sleeper_identity_matches_user_id()
    {
        var leagues = new LeaguesOptions { ["sleeper"] = new() { "L1" } };
        var provider = OwnedByTeam("L1", tokens: new[] { "u1", "token_b" });

        var sut = BuildSut(leagues, identity: ("sleeper", "u1"), ("sleeper", provider));

        Assert.True(Single(await sut.GetOwnershipAsync(PlayerId)).OwnedByMe);
    }

    [Fact]
    public async Task OwnedByMe_true_when_sleeper_identity_matches_username()
    {
        var leagues = new LeaguesOptions { ["sleeper"] = new() { "L1" } };
        var provider = OwnedByTeam("L1", tokens: new[] { "u1", "token_b" });

        // Configured with the handle, matched against the username token.
        var sut = BuildSut(leagues, identity: ("sleeper", "token_b"), ("sleeper", provider));

        Assert.True(Single(await sut.GetOwnershipAsync(PlayerId)).OwnedByMe);
    }

    [Fact]
    public async Task OwnedByMe_false_when_team_is_another_owner()
    {
        var leagues = new LeaguesOptions { ["sleeper"] = new() { "L1" } };
        var provider = OwnedByTeam("L1", tokens: new[] { "u2", "rival" });

        var sut = BuildSut(leagues, identity: ("sleeper", "u1"), ("sleeper", provider));

        Assert.False(Single(await sut.GetOwnershipAsync(PlayerId)).OwnedByMe);
    }

    [Fact]
    public async Task OwnedByMe_true_for_sleeper_co_owned_team()
    {
        // The owning team carries the primary owner plus a co-owner; my id is the co-owner.
        var leagues = new LeaguesOptions { ["sleeper"] = new() { "L1" } };
        var provider = OwnedByTeam("L1", tokens: new[] { "u1", "primary", "u2", "cohandle" });

        var sut = BuildSut(leagues, identity: ("sleeper", "u2"), ("sleeper", provider));

        Assert.True(Single(await sut.GetOwnershipAsync(PlayerId)).OwnedByMe);
    }

    [Fact]
    public async Task OwnedByMe_true_when_espn_identity_matches_owner_swid()
    {
        var leagues = new LeaguesOptions { ["espn"] = new() { "E1" } };
        var provider = OwnedByTeam("E1", tokens: new[] { "{MY-SWID}" });

        var sut = BuildSut(leagues, identity: ("espn", "{MY-SWID}"), ("espn", provider));

        Assert.True(Single(await sut.GetOwnershipAsync(PlayerId)).OwnedByMe);
    }

    [Fact]
    public async Task ConfiguredIdentity_that_matches_no_team_reads_neutral()
    {
        // Identity is configured but no team in the league carries it — a stale handle / typo.
        // Legitimate no-match: neutral, not an error.
        var leagues = new LeaguesOptions { ["sleeper"] = new() { "L1" } };
        var provider = OwnedByTeam("L1", tokens: new[] { "u2", "rival" });

        var sut = BuildSut(leagues, identity: ("sleeper", "ghost"), ("sleeper", provider));

        var entry = Single(await sut.GetOwnershipAsync(PlayerId));
        Assert.False(entry.OwnedByMe);
        Assert.Equal("r1", entry.TeamId); // still reports where the player actually sits
    }

    // ----- helpers -----

    private static PlayerOwnershipEntryDto Single(PlayerOwnershipDto dto) =>
        Assert.Single(dto.Ownerships);

    // Builds a provider whose league <paramref name="leagueId"/> has one team (r1) that owns the
    // player under test, carrying the given owner identity tokens.
    private static FakeProvider OwnedByTeam(string leagueId, string[] tokens) =>
        new(
            new Dictionary<string, RosterDto>
            {
                [leagueId] = new RosterDto(
                    leagueId,
                    new List<TeamWithPlayersDto>
                    {
                        new(
                            new TeamDto("r1", "Team 1", "Owner") { OwnerIdentityTokens = tokens },
                            new List<PlayerDto> { new(PlayerId, PlayerName, "TE", "DET") }
                        ),
                    }
                ),
            }
        );

    private static PlayerOwnershipService BuildSut(
        LeaguesOptions leagues,
        params (string provider, IFantasyProvider impl)[] providers
    ) => BuildSut(leagues, identity: null, providers);

    private static PlayerOwnershipService BuildSut(
        LeaguesOptions leagues,
        (string provider, string token)? identity,
        params (string provider, IFantasyProvider impl)[] providers
    ) => BuildSut(leagues, identity, NullLogger<PlayerOwnershipService>.Instance, providers);

    private static PlayerOwnershipService BuildSut(
        LeaguesOptions leagues,
        (string provider, string token)? identity,
        ILogger<PlayerOwnershipService> logger,
        params (string provider, IFantasyProvider impl)[] providers
    )
    {
        var snapshot = new PlayersSnapshot(
            new Dictionary<string, PlayerDetail>
            {
                [PlayerId] = new(PlayerId, PlayerName, "TE", "DET"),
            }
        );

        var resolver = new FakeResolver(
            providers.ToDictionary(p => p.provider, p => p.impl, StringComparer.OrdinalIgnoreCase)
        );

        var fakeIdentity = new FakeIdentity(
            identity is { } id ? new() { [id.provider] = id.token } : new()
        );

        return new PlayerOwnershipService(
            new FakeCatalog(snapshot),
            new LeagueRosterSnapshots(resolver, Options.Create(leagues)),
            new OwnedByMeMatcher(fakeIdentity),
            logger
        );
    }

    [Fact]
    public async Task GetOwnershipAsync_NotFound_WithUnmappedRemainder_FlagsIncomplete_NotAsserted()
    {
        var leagues = new LeaguesOptions { ["sleeper"] = new() { "L1" } };

        // Player is in no team's roster, but 2 references in this league could not be mapped.
        // The service must not assert "not owned" — the player may be one of the dropped references.
        var provider = new FakeProvider(
            new Dictionary<string, RosterDto>
            {
                ["L1"] = new RosterDto("L1", new List<TeamWithPlayersDto>(), UnmappedRemainder: 2),
            }
        );

        var sut = BuildSut(leagues, ("sleeper", provider));

        var entry = Single(await sut.GetOwnershipAsync(PlayerId));
        Assert.Null(entry.TeamId); // still not attributed to a team
        Assert.True(entry.DataIncomplete); // but flagged: not a trustworthy "not owned"
    }

    [Fact]
    public async Task GetOwnershipAsync_NotFound_FullyMapped_IsNotFlaggedIncomplete()
    {
        var leagues = new LeaguesOptions { ["sleeper"] = new() { "L1" } };

        // Fully mapped league (no remainder): a genuine, trustworthy "not owned".
        var provider = new FakeProvider(
            new Dictionary<string, RosterDto>
            {
                ["L1"] = new RosterDto("L1", new List<TeamWithPlayersDto>(), UnmappedRemainder: 0),
            }
        );

        var sut = BuildSut(leagues, ("sleeper", provider));

        var entry = Single(await sut.GetOwnershipAsync(PlayerId));
        Assert.Null(entry.TeamId);
        Assert.False(entry.DataIncomplete);
    }

    [Fact]
    public async Task GetOwnershipAsync_ProviderFailure_FlagsIncomplete_NotAsserted()
    {
        var leagues = new LeaguesOptions { ["sleeper"] = new() { "L1" } };

        // The roster fetch fails: the league is unavailable, so the service must not assert a
        // trustworthy "not owned" for it (GLOSSARY.md "Availability").
        var sut = BuildSut(leagues, ("sleeper", new FailingProvider()));

        var entry = Single(await sut.GetOwnershipAsync(PlayerId));
        Assert.Null(entry.TeamId);
        Assert.True(entry.DataIncomplete);
    }

    [Fact]
    public async Task GetOwnershipAsync_ProviderFailure_DoesNotLogIdentityMismatch()
    {
        var leagues = new LeaguesOptions { ["sleeper"] = new() { "L1" } };
        var logger = new RecordingLogger();

        var sut = BuildSut(
            leagues,
            identity: ("sleeper", "u1"),
            logger,
            ("sleeper", new FailingProvider())
        );

        await sut.GetOwnershipAsync(PlayerId);

        // No teams were loaded, so "identity matched no team" would be a spurious diagnostic.
        Assert.Empty(logger.Messages);
    }

    // ----- fakes -----

    private sealed class RecordingLogger : ILogger<PlayerOwnershipService>
    {
        public List<string> Messages { get; } = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Messages.Add(formatter(state, exception));
    }

    private sealed class FailingProvider : IFantasyProvider
    {
        public Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default) =>
            throw new HttpRequestException("league fetch failed");

        public Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default) =>
            throw new HttpRequestException("roster fetch failed");

        public Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
            string leagueId,
            int? week = null,
            CancellationToken ct = default
        ) => throw new HttpRequestException("waiver fetch failed");
    }

    private sealed class FakeIdentity(Dictionary<string, string> tokensByProvider) : IMyTeamIdentity
    {
        public string? GetIdentityToken(string provider) =>
            tokensByProvider.TryGetValue(provider, out var t) ? t : null;
    }

    private sealed class FakeResolver(Dictionary<string, IFantasyProvider> byName)
        : IProviderResolver
    {
        public IFantasyProvider Resolve(string provider) =>
            byName.TryGetValue(provider.Trim(), out var p)
                ? p
                : throw new ArgumentException($"Unknown provider '{provider}'.", nameof(provider));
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
