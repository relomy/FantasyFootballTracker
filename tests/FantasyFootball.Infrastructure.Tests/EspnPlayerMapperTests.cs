using System.Diagnostics.Metrics;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Infrastructure.Providers.Espn;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FantasyFootball.Infrastructure.Tests;

public sealed class EspnPlayerMapperTests
{
    private static EspnPlayerMapper CreateMapper(
        IPlayerIdCrosswalk crosswalk,
        IPlayerResolver resolver,
        IEspnPlayerIndex? index = null
    ) => new(crosswalk, resolver, NullLogger<EspnPlayerMapper>.Instance, index);

    // An id-only reference (a transaction names no one) takes its name, position and team from
    // ESPN's player index, so the same name fallback a roster reference gets can run.
    [Fact]
    public async Task An_id_only_reference_the_crosswalk_misses_maps_by_the_name_the_index_gives()
    {
        var crosswalk = new FakeCrosswalk();
        var resolver = new FakeResolver(byName: new() { ["Bob Catcher"] = Player("pB") });
        var index = new FakeIndex(
            new() { ["222"] = new EspnPlayerRef("222", "Bob Catcher", "WR", "DAL") }
        );
        var mapper = CreateMapper(crosswalk, resolver, index);

        var result = await mapper.Map(new EspnPlayerRef("222"), CancellationToken.None);

        Assert.Equal(EspnMappingOutcome.FallbackHit, result.Outcome);
        Assert.Equal("pB", result.Player!.PlayerId);
        Assert.True(result.Learned);
        Assert.Equal(("222", "pB"), crosswalk.LastLearn);
        Assert.Equal(("Bob Catcher", "WR", "DAL"), resolver.LastQuery);
    }

    [Fact]
    public async Task An_id_only_reference_the_index_does_not_know_stays_unmapped()
    {
        var mapper = CreateMapper(new FakeCrosswalk(), new FakeResolver(), new FakeIndex());

        var result = await mapper.Map(new EspnPlayerRef("222"), CancellationToken.None);

        Assert.Equal(EspnMappingOutcome.Unmapped, result.Outcome);
    }

    [Fact]
    public async Task The_index_is_not_asked_when_the_crosswalk_resolves_or_a_name_is_given()
    {
        var crosswalk = new FakeCrosswalk(new() { ["111"] = "pA" });
        var resolver = new FakeResolver(byId: new() { ["pA"] = Player("pA") });
        var index = new FakeIndex();
        var mapper = CreateMapper(crosswalk, resolver, index);

        await mapper.Map(new EspnPlayerRef("111"), CancellationToken.None);
        await mapper.Map(
            new EspnPlayerRef("222", "Bob Catcher", "WR", "DAL"),
            CancellationToken.None
        );

        Assert.Empty(index.Asked);
    }

    [Fact]
    public async Task CrosswalkHit_ResolvesCleanly_IsCrosswalkHit_NoNameCall_NoLearn()
    {
        var crosswalk = new FakeCrosswalk(new() { ["111"] = "pA" });
        var resolver = new FakeResolver(byId: new() { ["pA"] = Player("pA") });
        var mapper = CreateMapper(crosswalk, resolver);

        var result = await mapper.Map(
            new EspnPlayerRef("111", "Alice Runner", "RB", "SF"),
            CancellationToken.None
        );

        Assert.Equal(EspnMappingOutcome.CrosswalkHit, result.Outcome);
        Assert.Equal("pA", result.Player!.PlayerId);
        Assert.False(result.Learned);
        Assert.Equal(0, resolver.NameCalls);
        Assert.Equal(0, crosswalk.LearnCalls);
    }

    [Fact]
    public async Task CrosswalkMiss_NameMatches_IsFallbackHit_LearnForwarded_LearnedReflectsReturn()
    {
        var crosswalk = new FakeCrosswalk(); // empty
        var resolver = new FakeResolver(byName: new() { ["Bob Catcher"] = Player("pB") });
        var mapper = CreateMapper(crosswalk, resolver);

        var result = await mapper.Map(
            new EspnPlayerRef("222", "Bob Catcher", "WR", "DAL"),
            CancellationToken.None
        );

        Assert.Equal(EspnMappingOutcome.FallbackHit, result.Outcome);
        Assert.Equal("pB", result.Player!.PlayerId);
        Assert.True(result.Learned); // crosswalk newly learned 222 -> pB
        Assert.Equal(1, crosswalk.LearnCalls);
        Assert.Equal(("222", "pB"), crosswalk.LastLearn);
    }

    [Fact]
    public async Task CrosswalkMiss_NameMatches_ButAlreadyKnown_IsFallbackHit_NotLearned()
    {
        // Crosswalk already knows 222 -> pB but only via the learned sidecar; the primary miss still
        // takes the fallback path, and the learn-back reports "already there".
        var crosswalk = new FakeCrosswalk() { LearnResult = false };
        var resolver = new FakeResolver(byName: new() { ["Bob Catcher"] = Player("pB") });
        var mapper = CreateMapper(crosswalk, resolver);

        var result = await mapper.Map(
            new EspnPlayerRef("222", "Bob Catcher", "WR", "DAL"),
            CancellationToken.None
        );

        Assert.Equal(EspnMappingOutcome.FallbackHit, result.Outcome);
        Assert.False(result.Learned);
        Assert.Equal(1, crosswalk.LearnCalls);
    }

    [Fact]
    public async Task CrosswalkMiss_NamePresent_NoMatch_IsFallbackMiss_NoLearn()
    {
        var crosswalk = new FakeCrosswalk();
        var resolver = new FakeResolver(); // knows nobody
        var mapper = CreateMapper(crosswalk, resolver);

        var result = await mapper.Map(
            new EspnPlayerRef("222", "Nobody Known", "WR", "FA"),
            CancellationToken.None
        );

        Assert.Equal(EspnMappingOutcome.FallbackMiss, result.Outcome);
        Assert.Null(result.Player);
        Assert.False(result.Learned);
        Assert.Equal(1, resolver.NameCalls);
        Assert.Equal(0, crosswalk.LearnCalls);
    }

    [Fact]
    public async Task CrosswalkMiss_NoName_IsUnmapped_NoNameCall_NoLearn()
    {
        var crosswalk = new FakeCrosswalk();
        var resolver = new FakeResolver();
        var mapper = CreateMapper(crosswalk, resolver);

        var result = await mapper.Map(new EspnPlayerRef("222"), CancellationToken.None);

        Assert.Equal(EspnMappingOutcome.Unmapped, result.Outcome);
        Assert.Null(result.Player);
        Assert.Equal(0, resolver.NameCalls);
        Assert.Equal(0, crosswalk.LearnCalls);
    }

    [Fact]
    public async Task CrosswalkHit_ResolvesNull_NameMatches_IsFallbackHit_StaleRecovery()
    {
        // 333 is in the crosswalk but its internal id no longer resolves (stale snapshot).
        var crosswalk = new FakeCrosswalk(new() { ["333"] = "retired" });
        var resolver = new FakeResolver(byName: new() { ["Carl Deep"] = Player("pC") });
        var mapper = CreateMapper(crosswalk, resolver);

        var result = await mapper.Map(
            new EspnPlayerRef("333", "Carl Deep", "TE", "KC"),
            CancellationToken.None
        );

        Assert.Equal(EspnMappingOutcome.FallbackHit, result.Outcome);
        Assert.Equal("pC", result.Player!.PlayerId);
        Assert.Equal(1, resolver.NameCalls);
    }

    [Fact]
    public async Task CrosswalkHit_ResolvesNull_NoName_IsUnmapped()
    {
        var crosswalk = new FakeCrosswalk(new() { ["333"] = "retired" });
        var resolver = new FakeResolver(); // "retired" resolves to null; no name to try
        var mapper = CreateMapper(crosswalk, resolver);

        var result = await mapper.Map(new EspnPlayerRef("333"), CancellationToken.None);

        Assert.Equal(EspnMappingOutcome.Unmapped, result.Outcome);
        Assert.Null(result.Player);
        Assert.Equal(0, resolver.NameCalls);
    }

    [Fact]
    public async Task DefenseCrosswalkHit_DstVsDef_EmitsNoDriftMetric()
    {
        // The headline bug: DST (ESPN) vs DEF (Sleeper) is the same class — must NOT log drift.
        var crosswalk = new FakeCrosswalk(new() { ["dPHI"] = "phi" });
        var resolver = new FakeResolver(
            byId: new() { ["phi"] = new PlayerDto("phi", "Philadelphia", "DEF", "PHI") }
        );
        var mapper = CreateMapper(crosswalk, resolver);

        using var metrics = new DriftMetrics();
        await mapper.Map(
            new EspnPlayerRef("dPHI", "Philadelphia", "DST", "PHI"),
            CancellationToken.None
        );

        Assert.Equal(0, metrics.HardCount);
        Assert.Equal(0, metrics.SoftCount);
    }

    [Fact]
    public async Task CrosswalkHit_PositionClassChanged_EmitsHardDrift()
    {
        var crosswalk = new FakeCrosswalk(new() { ["111"] = "pA" });
        var resolver = new FakeResolver(
            byId: new() { ["pA"] = new PlayerDto("pA", "Player pA", "WR", "SF") }
        );
        var mapper = CreateMapper(crosswalk, resolver);

        using var metrics = new DriftMetrics();
        await mapper.Map(new EspnPlayerRef("111", "Player pA", "RB", "SF"), CancellationToken.None);

        Assert.Equal(1, metrics.HardCount);
        Assert.Equal(0, metrics.SoftCount);
    }

    [Fact]
    public async Task CrosswalkHit_TeamOnlyChanged_EmitsSoftDrift()
    {
        var crosswalk = new FakeCrosswalk(new() { ["111"] = "pA" });
        var resolver = new FakeResolver(
            byId: new() { ["pA"] = new PlayerDto("pA", "Player pA", "RB", "KC") }
        );
        var mapper = CreateMapper(crosswalk, resolver);

        using var metrics = new DriftMetrics();
        await mapper.Map(new EspnPlayerRef("111", "Player pA", "RB", "SF"), CancellationToken.None);

        Assert.Equal(0, metrics.HardCount);
        Assert.Equal(1, metrics.SoftCount);
    }

    [Fact]
    public async Task CrosswalkMiss_LowConfidenceNameMatch_ReturnsPlayer_ButDoesNotLearn()
    {
        // A low-confidence (ambiguous same-name) match must serve this request but never be
        // persisted to the learned crosswalk — that is how a wrong guess poisons permanently (#21).
        var crosswalk = new FakeCrosswalk();
        var resolver = new FakeResolver(
            byName: new() { ["Bob Catcher"] = Player("pB") },
            confidence: MatchConfidence.Low
        );
        var mapper = CreateMapper(crosswalk, resolver);

        var result = await mapper.Map(
            new EspnPlayerRef("222", "Bob Catcher", "WR", "DAL"),
            CancellationToken.None
        );

        Assert.Equal(EspnMappingOutcome.FallbackHit, result.Outcome);
        Assert.Equal("pB", result.Player!.PlayerId);
        Assert.False(result.Learned);
        Assert.Equal(0, crosswalk.LearnCalls);
    }

    [Fact]
    public async Task CrosswalkMiss_HighConfidenceNameMatch_Learns()
    {
        var crosswalk = new FakeCrosswalk();
        var resolver = new FakeResolver(
            byName: new() { ["Bob Catcher"] = Player("pB") },
            confidence: MatchConfidence.High
        );
        var mapper = CreateMapper(crosswalk, resolver);

        var result = await mapper.Map(
            new EspnPlayerRef("222", "Bob Catcher", "WR", "DAL"),
            CancellationToken.None
        );

        Assert.Equal(EspnMappingOutcome.FallbackHit, result.Outcome);
        Assert.True(result.Learned);
        Assert.Equal(1, crosswalk.LearnCalls);
    }

    // Lookup mode (ESPN's free agents and waivers, read in bulk): the same mapping, but read-only
    // and quiet. Roster mode keeps learning and logging each mapping at Information.
    [Theory]
    [InlineData(EspnMappingMode.Roster, 1, LogLevel.Information)]
    [InlineData(EspnMappingMode.Lookup, 0, LogLevel.Debug)]
    public async Task The_mode_decides_learning_and_the_per_mapping_log_level(
        EspnMappingMode mode,
        int learnCalls,
        LogLevel loudest
    )
    {
        var crosswalk = new FakeCrosswalk(new() { ["111"] = "pA" });
        var resolver = new FakeResolver(
            byId: new() { ["pA"] = Player("pA") },
            byName: new() { ["Bob Catcher"] = Player("pB") }
        );
        var logger = new RecordingLogger<EspnPlayerMapper>();
        var mapper = new EspnPlayerMapper(crosswalk, resolver, logger);

        var byId = await mapper.Map(new EspnPlayerRef("111", "Alice Runner", "RB", "SF"), mode);
        var byName = await mapper.Map(new EspnPlayerRef("222", "Bob Catcher", "RB", "SF"), mode);
        var none = await mapper.Map(new EspnPlayerRef("333", "Nobody Here", "RB", "SF"), mode);

        Assert.Equal("pA", byId.Player?.PlayerId);
        Assert.Equal("pB", byName.Player?.PlayerId);
        Assert.Null(none.Player);
        Assert.Equal(learnCalls, crosswalk.LearnCalls);
        Assert.Equal(loudest, logger.Entries.Max(e => e.Level));
    }

    // The mapping and drift counters describe roster mapping only: a bulk lookup (ESPN's free
    // agents and waivers) counts nothing. Measurements are told apart by a team tag no other
    // test uses, since the Meter is process-wide.
    [Theory]
    [InlineData(EspnMappingMode.Roster, true)]
    [InlineData(EspnMappingMode.Lookup, false)]
    public async Task Only_roster_mapping_counts_mapping_and_drift_metrics(
        EspnMappingMode mode,
        bool counted
    )
    {
        var crosswalk = new FakeCrosswalk(new() { ["111"] = "pA" });
        var resolver = new FakeResolver(
            byId: new() { ["pA"] = new PlayerDto("pA", "Alice Runner", "WR", "SF") },
            byName: new() { ["Bob Catcher"] = Player("pB") }
        );
        var mapper = CreateMapper(crosswalk, resolver);
        using var metrics = new TeamMetrics("QZT");

        // A crosswalk hit whose position drifted, then a crosswalk miss found by name.
        await mapper.Map(new EspnPlayerRef("111", "Alice Runner", "RB", "QZT"), mode);
        await mapper.Map(new EspnPlayerRef("222", "Bob Catcher", "RB", "QZT"), mode);

        string[] expected = counted
            ?
            [
                "drift.hard",
                "mapping.crosswalk.hit",
                "mapping.crosswalk.miss",
                "mapping.fallback.hit",
                "mapping.fallback.learned",
            ]
            : [];
        Assert.Equal(expected, metrics.Names.Order(StringComparer.Ordinal).Distinct());
    }

    // Records the names of the mapper's measurements tagged with one team.
    private sealed class TeamMetrics : IDisposable
    {
        private readonly MeterListener _listener = new();
        private readonly List<string> _names = [];

        public TeamMetrics(string team)
        {
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == "FantasyFootball.Espn")
                    listener.EnableMeasurementEvents(instrument);
            };
            _listener.SetMeasurementEventCallback<long>(
                (instrument, _, tags, _) =>
                {
                    foreach (var tag in tags)
                    {
                        if (tag.Key == "team" && Equals(tag.Value, team))
                        {
                            lock (_names)
                                _names.Add(instrument.Name);
                        }
                    }
                }
            );
            _listener.Start();
        }

        public IReadOnlyList<string> Names
        {
            get
            {
                lock (_names)
                    return [.. _names];
            }
        }

        public void Dispose() => _listener.Dispose();
    }

    private static PlayerDto Player(string id) => new(id, $"Player {id}", "RB", "SF");

    // Collects drift.hard / drift.soft counter measurements from the mapper's Meter.
    private sealed class DriftMetrics : IDisposable
    {
        private readonly MeterListener _listener = new();

        public long HardCount { get; private set; }
        public long SoftCount { get; private set; }

        public DriftMetrics()
        {
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == "FantasyFootball.Espn")
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };
            _listener.SetMeasurementEventCallback<long>(
                (instrument, measurement, _, _) =>
                {
                    if (instrument.Name == "drift.hard")
                        HardCount += measurement;
                    else if (instrument.Name == "drift.soft")
                        SoftCount += measurement;
                }
            );
            _listener.Start();
        }

        public void Dispose() => _listener.Dispose();
    }

    // -------------------- fakes --------------------

    private sealed class FakeCrosswalk : IPlayerIdCrosswalk
    {
        private readonly Dictionary<string, string> _map;

        public FakeCrosswalk(Dictionary<string, string>? map = null) => _map = map ?? new();

        public bool LearnResult { get; init; } = true;
        public int LearnCalls { get; private set; }
        public (string EspnId, string InternalId)? LastLearn { get; private set; }

        public string? MapEspnToInternal(string espnPlayerId) =>
            _map.TryGetValue(espnPlayerId, out var v) ? v : null;

        public IReadOnlyList<string> MapEspnToInternal(IEnumerable<string> espnPlayerIds) =>
            espnPlayerIds.Select(MapEspnToInternal).OfType<string>().ToArray();

        public bool TryLearnEspnToInternal(string espnPlayerId, string internalId)
        {
            LearnCalls++;
            LastLearn = (espnPlayerId, internalId);
            if (!LearnResult)
                return false;
            _map[espnPlayerId] = internalId;
            return true;
        }
    }

    private sealed class FakeIndex(Dictionary<string, EspnPlayerRef>? known = null)
        : IEspnPlayerIndex
    {
        public List<string> Asked { get; } = [];

        public Task<EspnPlayerRef?> FindAsync(string espnId, CancellationToken ct)
        {
            Asked.Add(espnId);
            return Task.FromResult(known?.GetValueOrDefault(espnId));
        }
    }

    private sealed class FakeResolver : IPlayerResolver
    {
        private readonly Dictionary<string, PlayerDto> _byId;
        private readonly Dictionary<string, PlayerDto> _byName;
        private readonly MatchConfidence _confidence;

        public FakeResolver(
            Dictionary<string, PlayerDto>? byId = null,
            Dictionary<string, PlayerDto>? byName = null,
            MatchConfidence confidence = MatchConfidence.High
        )
        {
            _byId = byId ?? new();
            _byName = byName ?? new();
            _confidence = confidence;
        }

        public int NameCalls { get; private set; }

        public (string? Name, string? Position, string? Team)? LastQuery { get; private set; }

        public Task<PlayerDto?> ResolveByInternalId(
            string playerId,
            CancellationToken ct = default
        ) => Task.FromResult(_byId.TryGetValue(playerId, out var p) ? p : null);

        public Task<NameMatch?> ResolveByNameAndMeta(
            string fullName,
            string? position = null,
            string? nflTeam = null,
            CancellationToken ct = default
        )
        {
            NameCalls++;
            LastQuery = (fullName, position, nflTeam);
            return Task.FromResult(
                _byName.TryGetValue(fullName, out var p) ? new NameMatch(p, _confidence) : null
            );
        }
    }
}
