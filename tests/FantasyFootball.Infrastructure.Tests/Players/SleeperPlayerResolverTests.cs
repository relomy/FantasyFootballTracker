using System.Net.Http;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Infrastructure.Players;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests.Players;

public sealed class SleeperPlayerResolverTests : IAsyncLifetime
{
    // Mirrors the live Sleeper payload behind #103: the KC running back carries a "III" suffix and
    // no espn_id, so ESPN's "Kenneth Walker III" must be resolved by name; a same-name free-agent
    // WR without the suffix also exists.
    private const string KennethWalkerPayload = """
        {
          "8151": { "full_name":"Kenneth Walker III", "position":"RB", "team":"KC" },
          "4634": { "full_name":"Kenneth Walker", "position":"WR", "team":null, "espn_id":2971595 }
        }
        """;

    private const string BaseName = "Sam Carter";
    private const string Target = "1";
    private const string Decoy = "2";

    private readonly StubHttpMessageHandler _handler = new();
    private readonly HttpClient _http;
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(),
        "fftracker-tests",
        Guid.NewGuid().ToString("N")
    );
    private readonly SleeperPlayersCatalog _catalog;
    private readonly SleeperPlayerResolver _resolver;

    public SleeperPlayerResolverTests()
    {
        _http = new HttpClient(_handler, disposeHandler: false)
        {
            BaseAddress = new Uri("https://api.sleeper.app/"),
        };

        var ranker = new FuzzyPlayerSearchRanker();
        _catalog = new SleeperPlayersCatalog(
            new FakeFactory(_http),
            Options.Create(
                new SleeperStoreOptions
                {
                    Directory = _dir,
                    FileName = "players-nfl.json.gz",
                    MetaFileName = "players-nfl.meta.json",
                    Compressed = true,
                    MaxAgeHours = 24,
                }
            ),
            NullLogger<SleeperPlayersCatalog>.Instance,
            ranker
        );
        _resolver = new SleeperPlayerResolver(
            _catalog,
            ranker,
            NullLogger<SleeperPlayerResolver>.Instance
        );
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        _http.Dispose();
        _handler.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }

        return Task.CompletedTask;
    }

    public static TheoryData<string> Suffixes => new() { "Jr.", "Sr.", "II", "III", "IV" };

    // Every suffix, in both directions (suffixed ESPN name vs suffixless Sleeper namesake, and the
    // reverse), with either position or team as the only metadata separating the namesakes.
    public static TheoryData<string, bool, bool> MetadataCases()
    {
        var data = new TheoryData<string, bool, bool>();
        foreach (var suffix in Suffixes)
        {
            foreach (var espnSuffixed in new[] { true, false })
            {
                data.Add(suffix, espnSuffixed, true);
                data.Add(suffix, espnSuffixed, false);
            }
        }

        return data;
    }

    [Fact]
    public void Suffix_exactness_ranks_below_any_metadata_and_cannot_make_metadata_confident()
    {
        // Any matching position or team outranks a suffix-exact name...
        Assert.True(
            SleeperPlayerResolver.ExactNameBoost
                < Math.Min(
                    SleeperPlayerResolver.TeamMatchBoost,
                    SleeperPlayerResolver.PositionMatchBoost
                )
        );
        // ...metadata alone never clears the learn margin (#21)...
        Assert.True(
            SleeperPlayerResolver.TeamMatchBoost + SleeperPlayerResolver.PositionMatchBoost
                < MatchConfidencePolicy.MinMargin
        );
        // ...but a suffix-exact name corroborated by both team and position does.
        Assert.True(
            SleeperPlayerResolver.ExactNameBoost
                + SleeperPlayerResolver.TeamMatchBoost
                + SleeperPlayerResolver.PositionMatchBoost
                >= MatchConfidencePolicy.MinMargin
        );
    }

    [Fact]
    public void Namesake_base_exceeds_any_non_namesake_score()
    {
        // The ranker really can reach its declared max...
        Assert.Equal(
            FuzzyPlayerSearchRanker.MaxScore,
            new FuzzyPlayerSearchRanker().Score(BaseName, BaseName, "RB", "KC")
        );
        // ...and no non-namesake, even with every boost, reaches a namesake's floor.
        Assert.True(
            SleeperPlayerResolver.NamesakeBase
                > FuzzyPlayerSearchRanker.MaxScore
                    + SleeperPlayerResolver.TeamMatchBoost
                    + SleeperPlayerResolver.PositionMatchBoost
                    + SleeperPlayerResolver.DstDefBoost
                    + SleeperPlayerResolver.DstTeamBoost
        );
    }

    public static TheoryData<string, bool> SuffixDirections()
    {
        var data = new TheoryData<string, bool>();
        foreach (var suffix in Suffixes)
        {
            data.Add(suffix, true);
            data.Add(suffix, false);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(SuffixDirections))]
    public async Task Namesake_matching_team_position_and_exact_suffix_resolves_high(
        string suffix,
        bool espnSuffixed
    )
    {
        // The decoy is an active namesake that matches neither team nor position, so the margin
        // is exactly ExactNameBoost + TeamMatchBoost + PositionMatchBoost: the learn boundary.
        var suffixed = $"{BaseName} {suffix}";
        var espnName = espnSuffixed ? suffixed : BaseName;
        var otherName = espnSuffixed ? BaseName : suffixed;
        StubPlayers(Payload((Target, espnName, "RB", "KC"), (Decoy, otherName, "WR", "BUF")));

        var match = await _resolver.ResolveByNameAndMeta(espnName, "RB", "KC");

        Assert.NotNull(match);
        Assert.Equal(Target, match.Player.PlayerId);
        Assert.Equal(MatchConfidence.High, match.Confidence);
    }

    [Fact]
    public async Task Suffixed_espn_name_resolves_to_suffixed_player_not_suffixless_namesake()
    {
        StubPlayers(KennethWalkerPayload);

        var match = await _resolver.ResolveByNameAndMeta("Kenneth Walker III", "RB", "KC");

        Assert.NotNull(match);
        Assert.Equal("8151", match.Player.PlayerId);
        Assert.Equal(MatchConfidence.High, match.Confidence);
    }

    [Fact]
    public async Task Suffixless_espn_name_breaks_same_name_tie_by_position_and_team()
    {
        StubPlayers(KennethWalkerPayload);

        var match = await _resolver.ResolveByNameAndMeta("Kenneth Walker", "RB", "KC");

        Assert.NotNull(match);
        Assert.Equal("8151", match.Player.PlayerId);
        // Only metadata separates the namesakes, so the guess must not be learned (#21).
        Assert.Equal(MatchConfidence.Low, match.Confidence);
    }

    [Fact]
    public async Task Same_name_collision_still_resolves_suffixless_player_by_its_meta()
    {
        StubPlayers(KennethWalkerPayload);

        var match = await _resolver.ResolveByNameAndMeta("Kenneth Walker", "WR", null);

        Assert.NotNull(match);
        Assert.Equal("4634", match.Player.PlayerId);
        // Meta alone separates the two, so the guess must not be learned (#21).
        Assert.Equal(MatchConfidence.Low, match.Confidence);
    }

    [Theory]
    [MemberData(nameof(MetadataCases))]
    public async Task Single_metadata_match_beats_suffix_exact_namesake(
        string suffix,
        bool espnSuffixed,
        bool positionSeparates
    )
    {
        var suffixed = $"{BaseName} {suffix}";
        var espnName = espnSuffixed ? suffixed : BaseName;
        var otherName = espnSuffixed ? BaseName : suffixed;
        // The decoy carries ESPN's exact name but misses one metadata hint the target matches.
        var (decoyPos, decoyTeam) = positionSeparates ? ("WR", "KC") : ("RB", "BUF");
        StubPlayers(
            Payload((Target, otherName, "RB", "KC"), (Decoy, espnName, decoyPos, decoyTeam))
        );

        var match = await _resolver.ResolveByNameAndMeta(espnName, "RB", "KC");

        Assert.NotNull(match);
        Assert.Equal(Target, match.Player.PlayerId);
        Assert.Equal(MatchConfidence.Low, match.Confidence);
    }

    [Theory]
    [InlineData("Sam Carter Jr.", "Sam Carter Jr.")]
    [InlineData("Sam Carter Sr.", "Sam Carter Sr.")]
    [InlineData("Sam Carter II", "Sam Carter II")]
    [InlineData("Sam Carter III", "Sam Carter III")]
    [InlineData("Sam Carter IV", "Sam Carter IV")]
    [InlineData("Sam Carter Jr", "Sam Carter Jr.")]
    [InlineData("Sam Carter", "Sam Carter")]
    public async Task Suffix_exactness_breaks_tie_when_metadata_is_equal(
        string espnName,
        string targetName
    )
    {
        var decoyName = targetName == BaseName ? $"{BaseName} III" : BaseName;
        StubPlayers(Payload((Target, targetName, "RB", "KC"), (Decoy, decoyName, "RB", "KC")));

        var match = await _resolver.ResolveByNameAndMeta(espnName, "RB", "KC");

        Assert.NotNull(match);
        Assert.Equal(Target, match.Player.PlayerId);
        Assert.Equal(MatchConfidence.Low, match.Confidence);
    }

    [Fact]
    public async Task Position_match_outranks_activity_among_namesakes_but_is_not_learned()
    {
        // #120 decision: ESPN's position is explicit metadata; activity is inferred and only
        // breaks exact ties. With no team to corroborate, a free-agent namesake whose position
        // matches (207) beats an active namesake whose Sleeper label differs (200), as Low.
        StubPlayers(Payload((Target, BaseName, "WR", "KC"), (Decoy, BaseName, "RB", null)));

        var match = await _resolver.ResolveByNameAndMeta(BaseName, "RB", null);

        Assert.NotNull(match);
        Assert.Equal(Decoy, match.Player.PlayerId);
        Assert.Equal(MatchConfidence.Low, match.Confidence);
    }

    [Theory]
    [MemberData(nameof(Suffixes))]
    public async Task Suffixless_espn_name_prefers_suffixed_player_over_free_agent_namesake(
        string suffix
    )
    {
        // #103 shape for every suffix: an active roster player outranks a free-agent namesake.
        StubPlayers(
            Payload((Target, $"{BaseName} {suffix}", "RB", "KC"), (Decoy, BaseName, "WR", null))
        );

        var match = await _resolver.ResolveByNameAndMeta(BaseName, "RB", "KC");

        Assert.NotNull(match);
        Assert.Equal(Target, match.Player.PlayerId);
        Assert.Equal(MatchConfidence.Low, match.Confidence);
    }

    // The resolver's first lookup loads the cold catalog from this stub.
    private void StubPlayers(string payload) =>
        _handler.AddJson("v1/players/nfl", payload, etag: "\"tag-103\"");

    private static string Payload(
        params (string Id, string Name, string Position, string? Team)[] players
    ) =>
        "{"
        + string.Join(
            ',',
            players.Select(p =>
                $$"""
                "{{p.Id}}": { "full_name":"{{p.Name}}", "position":"{{p.Position}}", "team":{{(
                    p.Team is null ? "null" : $"\"{p.Team}\""
                )}} }
                """
            )
        )
        + "}";

    private sealed class FakeFactory(HttpClient http) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => http;
    }
}
