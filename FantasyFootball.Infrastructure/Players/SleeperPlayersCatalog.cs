using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text.Json;
using FantasyFootball.Application.Players;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Players;

public sealed class SleeperPlayersCatalog : IPlayersCatalog
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<SleeperPlayersCatalog> _log;
    private readonly IPlayerSearchRanker _ranker;
    private readonly SleeperStoreOptions _opts;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile PlayersSnapshot? _snapshot; // cached in-memory map
    private volatile string? _etag; // last known etag

    private readonly ConcurrentDictionary<string, string> _espnToInternal = new(
        StringComparer.OrdinalIgnoreCase
    );

    /// <summary>
    /// Try to map an ESPN numeric player id to our canonical internal id.
    /// </summary>
    public bool TryMapEspnToInternal(string espnId, out string internalId)
    {
        if (_espnToInternal.TryGetValue(espnId, out var id))
        {
            internalId = id;
            return true;
        }
        internalId = string.Empty; // caller ignores on false
        return false;
    }

    public SleeperPlayersCatalog(
        IHttpClientFactory httpFactory,
        IOptions<SleeperStoreOptions> options,
        ILogger<SleeperPlayersCatalog> log,
        IPlayerSearchRanker ranker
    )
    {
        _httpFactory = httpFactory;
        _log = log;
        _ranker = ranker;
        _opts = options.Value;
    }

    public async Task WarmAsync(CancellationToken ct = default)
    {
        // Ensure directory exists
        Directory.CreateDirectory(_opts.Directory);

        // If file exists and is fresh enough, just load it to memory
        var (payloadPath, metaPath) = Paths();

        if (File.Exists(payloadPath) && File.Exists(metaPath))
        {
            var meta = await ReadMetaAsync(metaPath, ct);
            _etag = meta.Etag;

            var age = DateTimeOffset.UtcNow - meta.LastUpdatedUtc;
            if (age.TotalHours < _opts.MaxAgeHours)
            {
                _log.LogInformation(
                    "players catalog is fresh (age: {AgeHours:F1}h); loading from disk",
                    age.TotalHours
                );
                await LoadSnapshotFromDiskAsync(payloadPath, ct);
                return;
            }
        }

        // Otherwise attempt a conditional refresh
        await RefreshInternalAsync(force: false, ct);
    }

    public async Task<PlayersSnapshot> GetSnapshotAsync(CancellationToken ct = default)
    {
        if (_snapshot is not null)
        {
            return _snapshot;
        }

        await _gate.WaitAsync(ct);
        try
        {
            if (_snapshot is not null)
            {
                return _snapshot;
            }

            // If nothing on disk, WarmAsync will attempt download.
            await WarmAsync(ct);
            return _snapshot ?? new PlayersSnapshot(new Dictionary<string, PlayerLite>());
        }
        finally
        {
            _gate.Release();
        }
    }

    // --------------- helpers ---------------
    public async Task RefreshAsync(CancellationToken ct = default) =>
        await RefreshInternalAsync(force: true, ct);

    private async Task RefreshInternalAsync(bool force, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var (payloadPath, metaPath) = Paths();
            var client = _httpFactory.CreateClient("Sleeper");

            using var req = new HttpRequestMessage(HttpMethod.Get, "v1/players/nfl");
            if (!force && !string.IsNullOrWhiteSpace(_etag))
            {
                req.Headers.IfNoneMatch.Add(new EntityTagHeaderValue(_etag));
            }

            using var res = await client.SendAsync(
                req,
                HttpCompletionOption.ResponseHeadersRead,
                ct
            );

            if (res.StatusCode == System.Net.HttpStatusCode.NotModified)
            {
                _log.LogInformation("players catalog not modified (etag={Etag})", _etag);
                // Keep existing _snapshot; update meta timestamp
                await WriteMetaAsync(metaPath, _etag, DateTimeOffset.UtcNow, ct);
                return;
            }

            res.EnsureSuccessStatusCode();

            // Download to memory stream then to a temp file (atomic replacement)
            var newEtag = res.Headers.ETag?.Tag;
            await using var contentStream = await res.Content.ReadAsStreamAsync(ct);

            var tmp = payloadPath + ".tmp";
            await using (var fs = File.Create(tmp))
            {
                Stream target = fs;
                if (_opts.Compressed)
                {
                    using var gzip = new GZipStream(
                        target,
                        CompressionLevel.Optimal,
                        leaveOpen: true
                    );
                    await contentStream.CopyToAsync(gzip, ct);
                }
                else
                {
                    await contentStream.CopyToAsync(target, ct);
                }
            }

            // Move tmp into place atomically
            if (File.Exists(payloadPath))
            {
                File.Delete(payloadPath);
            }

            File.Move(tmp, payloadPath);

            await WriteMetaAsync(metaPath, newEtag, DateTimeOffset.UtcNow, ct);
            _etag = newEtag;

            _log.LogInformation("players catalog refreshed (etag={Etag})", _etag);

            // Load snapshot into memory
            await LoadSnapshotFromDiskAsync(payloadPath, ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task LoadSnapshotFromDiskAsync(string payloadPath, CancellationToken ct)
    {
        await using var fs = File.OpenRead(payloadPath);
        Stream src = fs;
        if (_opts.Compressed)
        {
            using var gzip = new GZipStream(src, CompressionMode.Decompress, leaveOpen: true);
            var dict =
                await JsonSerializer.DeserializeAsync<Dictionary<string, SleeperPlayer>>(
                    gzip,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web),
                    ct
                ) ?? new Dictionary<string, SleeperPlayer>();
            _snapshot = new PlayersSnapshot(ToLite(dict));
        }
        else
        {
            var dict =
                await JsonSerializer.DeserializeAsync<Dictionary<string, SleeperPlayer>>(
                    src,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web),
                    ct
                ) ?? new Dictionary<string, SleeperPlayer>();
            _snapshot = new PlayersSnapshot(ToLite(dict));
        }
    }

    private Dictionary<string, PlayerLite> ToLite(Dictionary<string, SleeperPlayer> raw)
    {
        var result = new Dictionary<string, PlayerLite>(raw.Count, StringComparer.Ordinal);
        _espnToInternal.Clear();

        foreach (var (id, p) in raw)
        {
            var full = !string.IsNullOrWhiteSpace(p.full_name)
                ? p.full_name!
                : $"{p.first_name} {p.last_name}".Trim();

            result[id] = new PlayerLite(
                FullName: string.IsNullOrWhiteSpace(full) ? id : full,
                Position: p.position ?? "UNK",
                NflTeam: p.team ?? "FA",
                PlayerId: id,
                SearchRank: p.search_rank
            );

            if (!string.IsNullOrEmpty(p.espn_id))
            {
                _espnToInternal.TryAdd(p.espn_id, id);
            }
        }

        return result;
    }

    private static async Task WriteMetaAsync(
        string metaPath,
        string? etag,
        DateTimeOffset when,
        CancellationToken ct
    )
    {
        var meta = new CatalogMeta(etag, when, FormatVersion: 1);
        var json = JsonSerializer.Serialize(
            meta,
            new JsonSerializerOptions { WriteIndented = true }
        );
        await File.WriteAllTextAsync(metaPath, json, ct);
    }

    private static async Task<CatalogMeta> ReadMetaAsync(string metaPath, CancellationToken ct)
    {
        var json = await File.ReadAllTextAsync(metaPath, ct);
        var meta =
            JsonSerializer.Deserialize<CatalogMeta>(json)
            ?? new CatalogMeta(null, DateTimeOffset.MinValue, 1);
        return meta;
    }

    private (string payloadPath, string metaPath) Paths()
    {
        var dir = _opts.Directory;
        var payloadPath = Path.Combine(dir, _opts.FileName);
        var metaPath = Path.Combine(dir, _opts.MetaFileName);
        return (payloadPath, metaPath);
    }

    public async Task<PlayersCatalogStatus> GetStatusAsync(CancellationToken ct = default)
    {
        // Ensure we have at least a snapshot (may load from disk or warm)
        var snapshot = await GetSnapshotAsync(ct);

        // Try read meta if present
        var (_, metaPath) = Paths();
        string? etag = null;
        DateTimeOffset? lastUpdated = null;
        if (File.Exists(metaPath))
        {
            var meta = await ReadMetaAsync(metaPath, ct);
            etag = meta.Etag;
            lastUpdated = meta.LastUpdatedUtc;
        }

        return new PlayersCatalogStatus(etag, lastUpdated, snapshot.Count);
    }

    public async Task<IReadOnlyList<PlayerLite>> SearchByNameAsync(
        string query,
        int limit = 10,
        CancellationToken ct = default
    )
    {
        var snapshot = await GetSnapshotAsync(ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(query) || snapshot.Count == 0)
        {
            return Array.Empty<PlayerLite>();
        }

        // Keep only a small top-K pool while scanning to reduce allocations and sort cost.
        var poolSize = Math.Max(limit * 6, 48);
        var heap = new PriorityQueue<(PlayerLite Player, int Score), int>(); // min-heap by Score
        var total = snapshot.Count;
        int seen = 0,
            dropped = 0;

        foreach (var lite in snapshot.All)
        {
            var score = _ranker.Score(query, lite.FullName, lite.Position, lite.NflTeam);
            if (score == int.MinValue)
                continue;

            heap.Enqueue((lite, score), score);
            seen++;

            if (heap.Count > poolSize)
            {
                heap.Dequeue(); // drop current worst
                dropped++;
            }
        }

        if (heap.Count == 0)
        {
            return Array.Empty<PlayerLite>();
        }

        // Drain heap (ascending by score), then do a tiny sort.
        var candidates = new List<(PlayerLite Player, int Score)>(heap.Count);
        while (heap.TryDequeue(out var elem, out var pri))
        {
            candidates.Add((elem.Player, pri));
        }

        var ordered = candidates
            .OrderByDescending(p => p.Score)
            .ThenBy(p => p.Player.SearchRank ?? int.MaxValue) // lower rank = better
            .ThenByDescending(p =>
                !string.Equals(p.Player.NflTeam, "FA", StringComparison.OrdinalIgnoreCase)
            )
            .ThenBy(p => p.Player.FullName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var bestScore = ordered[0].Score;

        // --- Adaptive floor: keep strong matches, trim obvious junk ---
        // Stricter for ultra-short queries to avoid noise.
        var isShort = query.Trim().Length < 3;
        var baseline = isShort ? 85 : 70; // hard floor
        var bandTop = isShort ? 10 : 15; // keep near-best within this band

        var floor = Math.Max(baseline, bestScore - bandTop);

        var filtered = ordered
            .Where(p => p.Score >= floor)
            .Take(Math.Max(1, limit))
            .Select(p => p.Player)
            .ToArray();

        // ---- Diagnostics (cheap; gated by log level) ----
        if (_log.IsEnabled(LogLevel.Debug))
        {
            _log.LogDebug(
                "player-search q='{Query}' limit={Limit} total={Total} pool={Pool} scanned={Seen} dropped={Dropped} best={Best} floor={Floor} kept={Kept}",
                query,
                limit,
                total,
                poolSize,
                seen,
                dropped,
                bestScore,
                floor,
                filtered.Length
            );
        }

        // Optional: show top few candidates with scores at TRACE
        if (_log.IsEnabled(LogLevel.Trace))
        {
            var preview = ordered
                .Take(5)
                .Select(c =>
                    $"{c.Player.FullName} [{c.Player.Position}/{c.Player.NflTeam}] score={c.Score} rank={c.Player.SearchRank}"
                )
                .ToArray();
            _log.LogTrace(
                "player-search top candidates for '{Query}': {Preview}",
                query,
                string.Join(" | ", preview)
            );
        }

        return filtered;
    }

    private sealed record CatalogMeta(
        string? Etag,
        DateTimeOffset LastUpdatedUtc,
        int FormatVersion
    );
}
