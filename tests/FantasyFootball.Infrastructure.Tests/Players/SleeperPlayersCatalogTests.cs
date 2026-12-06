using System.Net;
using System.Net.Http;
using System.Text.Json;
using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Players;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests.Players;

public class FileBackedPlayersCatalogTests
{
    // #110: a cold GetSnapshotAsync must not re-enter the catalog's gate through WarmAsync.
    private static readonly TimeSpan ColdLoadBound = TimeSpan.FromSeconds(10);

    // Fresh temp directory; MaxAgeHours = 0 makes anything on disk stale.
    private static SleeperStoreOptions StaleOptions() =>
        new()
        {
            Directory = Path.Combine(
                Path.GetTempPath(),
                "fftracker-tests",
                Guid.NewGuid().ToString("N")
            ),
            FileName = "players-nfl.json.gz",
            MetaFileName = "players-nfl.meta.json",
            Compressed = true,
            MaxAgeHours = 0,
        };

    private static (
        SleeperPlayersCatalog Catalog,
        StubHttpMessageHandler Stub,
        string Dir,
        HttpClient Http
    ) Build(Action<StubHttpMessageHandler>? seed = null, SleeperStoreOptions? opts = null)
    {
        var dir = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "fftracker-tests",
            Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(dir);

        var handler = new StubHttpMessageHandler();
        seed?.Invoke(handler);

        // default players payload
        handler.AddJson(
            "v1/players/nfl",
            """
            {
              "p1": { "full_name":"Player One", "position":"RB", "team":"SF" },
              "p2": { "full_name":"Player Two", "position":"WR", "team":"MIN" }
            }
            """,
            etag: "\"tag-1\""
        );

        var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.sleeper.app/") };
        var httpFactory = new FakeFactory(http);

        var options = Options.Create(
            opts
                ?? new SleeperStoreOptions
                {
                    Directory = dir,
                    FileName = "players-nfl.json.gz",
                    MetaFileName = "players-nfl.meta.json",
                    MaxAgeHours = 24,
                    Compressed = true,
                }
        );

        IPlayerSearchRanker ranker = new StubRanker();

        var catalog = new SleeperPlayersCatalog(
            httpFactory,
            options,
            NullLogger<SleeperPlayersCatalog>.Instance,
            ranker
        );
        return (catalog, handler, dir, http);
    }

    [Fact]
    public async Task Cold_start_downloads_and_builds_snapshot()
    {
        var (cat, _, dir, http) = Build();
        using var ownedHttp = http;
        await cat.WarmAsync();

        var snap = await cat.GetSnapshotAsync();
        Assert.True(snap.Count >= 2);

        // files exist
        Assert.True(File.Exists(Path.Combine(dir, "players-nfl.json.gz")));
        Assert.True(File.Exists(Path.Combine(dir, "players-nfl.meta.json")));
    }

    [Fact]
    public async Task Cold_snapshot_with_missing_file_downloads_without_warm()
    {
        var (cat, _, _, http) = Build();
        using var ownedHttp = http;

        var snap = await cat.GetSnapshotAsync().WaitAsync(ColdLoadBound);

        Assert.True(snap.TryGet("p1", out _));
    }

    [Fact]
    public async Task Cold_snapshot_with_stale_file_refreshes_without_warm()
    {
        var opts = StaleOptions();
        await SeedDiskAsync(opts);

        var (cat, _, _, http) = Build(opts: opts);
        using var ownedHttp = http;

        var snap = await cat.GetSnapshotAsync().WaitAsync(ColdLoadBound);

        Assert.True(snap.TryGet("p1", out _));
    }

    // API restart with a stale file and a stored etag: the 304 must still load the disk file.
    [Fact]
    public async Task Cold_snapshot_with_stale_file_not_modified_loads_from_disk()
    {
        var opts = StaleOptions();
        await SeedDiskAsync(opts);

        var (cat, stub, _, http) = Build(opts: opts);
        using var ownedHttp = http;
        stub.AddNotModified("v1/players/nfl", "\"tag-1\"");

        var snap = await cat.GetSnapshotAsync().WaitAsync(ColdLoadBound);

        Assert.Single(stub.RequestedPaths);
        Assert.True(snap.TryGet("p1", out _));
        Assert.True(snap.TryGet("p2", out _));
    }

    [Fact]
    public async Task Concurrent_cold_snapshots_fetch_once()
    {
        var (cat, stub, _, http) = Build();
        using var ownedHttp = http;
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        stub.ResponseGate = release.Task;

        var first = cat.GetSnapshotAsync();
        var second = cat.GetSnapshotAsync();
        release.SetResult();
        var snaps = await Task.WhenAll(first, second).WaitAsync(ColdLoadBound);

        Assert.Single(stub.RequestedPaths);
        Assert.All(snaps, s => Assert.True(s.TryGet("p1", out _)));
    }

    [Fact]
    public async Task Stale_file_not_modified_keeps_existing()
    {
        var (cat, stub, dir, http) = Build();
        using var ownedHttp = http;
        await cat.WarmAsync();

        // mark files older than 1 day to force refresh
        var payload = Path.Combine(dir, "players-nfl.json.gz");
        var meta = Path.Combine(dir, "players-nfl.meta.json");
        File.SetLastWriteTimeUtc(payload, DateTime.UtcNow.AddDays(-2));
        File.SetLastWriteTimeUtc(meta, DateTime.UtcNow.AddDays(-2));

        // respond 304
        stub.AddNotModified("v1/players/nfl", "\"tag-1\"");

        var snap2 = await cat.GetSnapshotAsync();
        Assert.True(snap2.Count >= 2); // unchanged
    }

    [Fact]
    public async Task Stale_file_modified_replaces_snapshot()
    {
        // Stale options force a refresh on every WarmAsync() call.
        var (cat, stub, _, http) = Build(opts: StaleOptions());
        using var ownedHttp = http;
        await cat.WarmAsync();

        // respond 200 with new player
        stub.AddJson(
            "v1/players/nfl",
            """
            {
              "p1": { "full_name":"Player One", "position":"RB", "team":"SF" },
              "p3": { "full_name":"Player Three", "position":"TE", "team":"DET" }
            }
            """,
            HttpStatusCode.OK,
            etag: "\"tag-2\""
        );

        await cat.WarmAsync();
        var snap = await cat.GetSnapshotAsync();

        // p3 visible
        Assert.True(snap.TryGet("p3", out var p3));
        Assert.Equal("Player Three", p3.FullName);
    }

    [Fact]
    public async Task Detail_projection_parses_tier1_fields_from_payload()
    {
        // Stale options force a refresh so the seeded payload is used.
        var (cat, stub, _, http) = Build(opts: StaleOptions());
        using var ownedHttp = http;

        stub.AddJson(
            "v1/players/nfl",
            """
            {
              "8130": {
                "full_name": "Trey McBride",
                "position": "TE",
                "team": "ARI",
                "injury_status": "Questionable",
                "age": 26,
                "years_exp": 4
              },
              "rookie": {
                "full_name": "Fresh Rookie",
                "position": "WR",
                "team": "FA",
                "years_exp": 0
              }
            }
            """,
            HttpStatusCode.OK,
            etag: "\"tag-tier1\""
        );

        await cat.WarmAsync();

        var detail = await cat.GetPlayerAsync("8130");
        Assert.NotNull(detail);
        Assert.Equal("8130", detail.PlayerId);
        Assert.Equal("Trey McBride", detail.FullName);
        Assert.Equal("TE", detail.Position);
        Assert.Equal("ARI", detail.NflTeam);
        // Normalized once at build time to the injury status code (GLOSSARY.md "Injury status").
        Assert.Equal("Q", detail.InjuryStatus);
        Assert.Equal(26, detail.Age);
        Assert.Equal(4, detail.YearsExperience);
        // Bye week has no source in the bulk payload yet (see #36) — stays null.
        Assert.Null(detail.ByeWeek);

        // Absent Tier-1 fields degrade to null; a real 0 (rookie experience) is preserved.
        var rookie = await cat.GetPlayerAsync("rookie");
        Assert.NotNull(rookie);
        Assert.Null(rookie.InjuryStatus);
        Assert.Null(rookie.Age);
        Assert.Equal(0, rookie.YearsExperience);
    }

    [Fact]
    public async Task GetPlayerAsync_unknown_id_returns_null()
    {
        var (cat, _, _, http) = Build();
        using var ownedHttp = http;
        await cat.WarmAsync();

        Assert.Null(await cat.GetPlayerAsync("does-not-exist"));
    }

    [Fact]
    public async Task Search_preserves_ranked_projection_and_espn_mapping()
    {
        var (cat, stub, _, http) = Build(opts: StaleOptions());
        using var ownedHttp = http;

        stub.AddJson(
            "v1/players/nfl",
            """
            {
              "low-rank": { "full_name":"Player Alpha", "position":"WR", "team":"FA", "search_rank":80, "espn_id":"100" },
              "high-rank": { "full_name":"Player Beta", "position":"RB", "team":"SF", "search_rank":2, "espn_id":"200" }
            }
            """,
            HttpStatusCode.OK,
            etag: "\"tag-ranked\""
        );

        await cat.WarmAsync();

        var results = await cat.SearchByNameAsync("Player", limit: 1);

        var player = Assert.Single(results);
        Assert.Equal("high-rank", player.PlayerId);
        Assert.Equal("Player Beta", player.FullName);
        Assert.Equal("RB", player.Position);
        Assert.Equal("SF", player.NflTeam);
        Assert.True(cat.TryMapEspnToInternal("200", out var internalId));
        Assert.Equal("high-rank", internalId);
    }

    [Fact]
    public async Task Internal_ids_map_back_to_their_espn_id_from_the_payload()
    {
        var (cat, stub, _, http) = Build(opts: StaleOptions());
        using var ownedHttp = http;
        stub.AddJson(
            "v1/players/nfl",
            """
            {
              "solo": { "full_name":"Solo Player", "position":"WR", "espn_id":"100" },
              "none": { "full_name":"No Espn", "position":"TE" }
            }
            """,
            HttpStatusCode.OK,
            etag: "\"tag-reverse\""
        );
        await cat.WarmAsync();

        Assert.True(cat.TryMapInternalToEspn("solo", out var espnId));
        Assert.Equal("100", espnId);
        Assert.False(cat.TryMapInternalToEspn("none", out _));
    }

    [Fact]
    public async Task A_defense_maps_both_ways_to_its_espn_dst_id_by_nfl_team()
    {
        // Sleeper DEF rows carry no espn_id; ESPN D/ST ids are -(16000 + ESPN proTeamId), and
        // Sleeper's WAS is ESPN's WSH (28). See the wiki's issue172-pr2-espn-evidence.
        var (cat, stub, _, http) = Build(opts: StaleOptions());
        using var ownedHttp = http;
        stub.AddJson(
            "v1/players/nfl",
            """
            {
              "HOU": { "first_name":"Houston", "last_name":"Texans", "position":"DEF", "team":"HOU" },
              "WAS": { "first_name":"Washington", "last_name":"Commanders", "position":"DEF", "team":"WAS" },
              "XYZ": { "first_name":"Nowhere", "last_name":"Team", "position":"DEF", "team":"XYZ" }
            }
            """,
            HttpStatusCode.OK,
            etag: "\"tag-def\""
        );
        await cat.WarmAsync();

        Assert.True(cat.TryMapInternalToEspn("HOU", out var hou));
        Assert.Equal("-16034", hou);
        Assert.True(cat.TryMapInternalToEspn("WAS", out var was));
        Assert.Equal("-16028", was);
        Assert.False(cat.TryMapInternalToEspn("XYZ", out _));
        Assert.True(cat.TryMapEspnToInternal("-16034", out var internalId));
        Assert.Equal("HOU", internalId);
    }

    [Fact]
    public async Task Two_players_sharing_an_espn_id_leave_it_with_the_first_in_the_payload()
    {
        var (cat, stub, _, http) = Build(opts: StaleOptions());
        using var ownedHttp = http;
        stub.AddJson(
            "v1/players/nfl",
            """
            {
              "first": { "full_name":"First Player", "position":"WR", "espn_id":"100" },
              "second": { "full_name":"Second Player", "position":"WR", "espn_id":"100" }
            }
            """,
            HttpStatusCode.OK,
            etag: "\"tag-shared\""
        );
        await cat.WarmAsync();

        Assert.True(cat.TryMapEspnToInternal("100", out var internalId));
        Assert.Equal("first", internalId);
        Assert.True(cat.TryMapInternalToEspn("first", out _));
        Assert.False(cat.TryMapInternalToEspn("second", out _));
    }

    // --- helpers ---

    // Writes the default payload and its meta (etag "tag-1") to opts.Directory, as a previous run would.
    private static async Task SeedDiskAsync(SleeperStoreOptions opts)
    {
        var (seeder, _, _, seederHttp) = Build(opts: opts);
        using (seederHttp)
        {
            await seeder.WarmAsync();
        }
    }

    private sealed class StubRanker : IPlayerSearchRanker
    {
        public string ExtractLastName(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName))
            {
                return string.Empty;
            }

            var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                return string.Empty;
            }

            // helper: common suffixes
            static bool IsSuffix(string s)
            {
                if (string.IsNullOrWhiteSpace(s))
                {
                    return false;
                }

                var t = s.Trim().TrimEnd('.');
                return t.Equals("Jr", StringComparison.OrdinalIgnoreCase)
                    || t.Equals("Sr", StringComparison.OrdinalIgnoreCase)
                    || t.Equals("II", StringComparison.OrdinalIgnoreCase)
                    || t.Equals("III", StringComparison.OrdinalIgnoreCase)
                    || t.Equals("IV", StringComparison.OrdinalIgnoreCase)
                    || t.Equals("V", StringComparison.OrdinalIgnoreCase);
            }

            var lastIdx = parts.Length - 1;
            var last = parts[lastIdx];
            if (IsSuffix(last) && lastIdx > 0)
            {
                lastIdx--;
                last = parts[lastIdx];
            }

            // handle "St. Brown" compound surname
            if (
                lastIdx > 0
                && (
                    parts[lastIdx - 1].Equals("St", StringComparison.OrdinalIgnoreCase)
                    || parts[lastIdx - 1].Equals("St.", StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                return parts[lastIdx - 1] + " " + last;
            }

            return last;
        }

        public string Normalize(string text)
        {
            // Minimal normalization for tests (enough for prefix-index logic):
            // - null/empty guard
            // - trim
            // - lowercase invariant
            // (Production uses a richer normalization; tests don’t need diacritics stripping.)
            return string.IsNullOrWhiteSpace(text) ? string.Empty : text.Trim().ToLowerInvariant();
        }

        public int Score(string query, string fullName, string position, string nflTeam)
        {
            if (string.IsNullOrWhiteSpace(query) || string.IsNullOrWhiteSpace(fullName))
            {
                return int.MinValue;
            }

            var q = query.Trim().ToLowerInvariant();
            var n = fullName.ToLowerInvariant();
            if (n == q)
            {
                return 10_000;
            }

            if (n.StartsWith(q))
            {
                return 5_000;
            }
            // small bias if position token appears in query
            var posBonus =
                (!string.IsNullOrEmpty(position) && q.Contains(position.ToLowerInvariant()))
                    ? 50
                    : 0;
            // fallback: inverse edit proxy via length similarity (cheap, deterministic)
            var sim = 1_000 - Math.Abs(n.Length - q.Length);
            return sim + posBonus;
        }
    }
}
