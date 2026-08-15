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

    // lifecycle
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile PlayersSnapshot? _snapshot; // cached immutable snapshot
    private volatile PlayersIndex? _index; // cached search index
    private volatile string? _etag; // last known players etag

    // ESPN → internal id crosswalk (rebuilt with snapshot)
    private readonly ConcurrentDictionary<string, string> _espnToInternal = new(
        StringComparer.OrdinalIgnoreCase
    );

    // store handles disk/network mechanics
    private readonly PlayersStore _store;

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
        _store = new PlayersStore(_opts, log);
    }

    // ------------ IPlayersCatalog ------------

    public async Task WarmAsync(CancellationToken ct = default)
    {
        // Ensure directory exists
        Directory.CreateDirectory(_opts.Directory);

        var (payloadPath, metaPath) = _store.Paths();

        // If file exists and is fresh enough, just load it to memory
        if (File.Exists(payloadPath) && File.Exists(metaPath))
        {
            var meta = await _store.ReadMetaAsync(metaPath, ct);
            _etag = meta.Etag;

            var age = DateTimeOffset.UtcNow - meta.LastUpdatedUtc;
            if (age.TotalHours < _opts.MaxAgeHours)
            {
                _log.LogInformation(
                    "players catalog is fresh (age: {AgeHours:F1}h); loading from disk",
                    age.TotalHours
                );
                await LoadSnapshotAsync(payloadPath, ct);
                return;
            }
        }

        await RefreshInternalAsync(force: false, ct);
    }

    public async Task<PlayersSnapshot> GetSnapshotAsync(CancellationToken ct = default)
    {
        if (_snapshot is not null)
            return _snapshot;

        await _gate.WaitAsync(ct);
        try
        {
            if (_snapshot is not null)
                return _snapshot;

            await WarmAsync(ct);
            return _snapshot ?? new PlayersSnapshot(new Dictionary<string, PlayerDetail>());
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<PlayerDetail?> GetPlayerAsync(string playerId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(playerId))
        {
            return null;
        }

        var snapshot = await GetSnapshotAsync(ct);
        return snapshot.TryGetDetail(playerId, out var detail) ? detail : null;
    }

    public async Task<PlayersCatalogStatus> GetStatusAsync(CancellationToken ct = default)
    {
        var snapshot = await GetSnapshotAsync(ct);

        var (_, metaPath) = _store.Paths();
        string? etag = null;
        DateTimeOffset? lastUpdated = null;
        if (File.Exists(metaPath))
        {
            var meta = await _store.ReadMetaAsync(metaPath, ct);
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
        var index = _index; // local for thread-safety
        if (string.IsNullOrWhiteSpace(query) || snapshot.Count == 0 || index is null)
        {
            return Array.Empty<PlayerLite>();
        }

        return index.Search(query, limit, _ranker, snapshot, _log);
    }

    public async Task RefreshAsync(CancellationToken ct = default) =>
        await RefreshInternalAsync(force: true, ct);

    // ------------ public helper used elsewhere ------------

    /// <summary>Try to map an ESPN numeric player id to our canonical internal id.</summary>
    public bool TryMapEspnToInternal(string espnId, out string internalId)
    {
        if (_espnToInternal.TryGetValue(espnId, out var id))
        {
            internalId = id;
            return true;
        }
        internalId = string.Empty;
        return false;
    }

    // ------------ internal mechanics ------------

    private async Task RefreshInternalAsync(bool force, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var (payloadPath, metaPath) = _store.Paths();
            var http = _httpFactory.CreateClient("Sleeper");

            using var req = new HttpRequestMessage(HttpMethod.Get, "v1/players/nfl");
            if (!force && !string.IsNullOrWhiteSpace(_etag))
            {
                req.Headers.IfNoneMatch.Add(new EntityTagHeaderValue(_etag));
            }

            using var res = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);

            if (res.StatusCode == System.Net.HttpStatusCode.NotModified)
            {
                _log.LogInformation("players catalog not modified (etag={Etag})", _etag);
                await _store.WriteMetaAsync(metaPath, _etag, DateTimeOffset.UtcNow, ct);
                return;
            }

            res.EnsureSuccessStatusCode();
            var newEtag = res.Headers.ETag?.Tag;

            await using var src = await res.Content.ReadAsStreamAsync(ct);
            await _store.WritePayloadAsync(payloadPath, src, _opts.Compressed, ct);
            await _store.WriteMetaAsync(metaPath, newEtag, DateTimeOffset.UtcNow, ct);

            _etag = newEtag;

            _log.LogInformation("players catalog refreshed (etag={Etag})", _etag);

            await LoadSnapshotAsync(payloadPath, ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task LoadSnapshotAsync(string payloadPath, CancellationToken ct)
    {
        await using var fs = File.OpenRead(payloadPath);
        var raw = await _store.ReadPlayersAsync(fs, _opts.Compressed, ct);

        // Build new snapshot + index into locals, then swap atomically
        var (snapshot, index, espnMap) = BuildSnapshotAndIndex(raw, _ranker, _log);

        _snapshot = snapshot;
        _index = index;

        _espnToInternal.Clear();
        foreach (var kv in espnMap)
        {
            _espnToInternal.TryAdd(kv.Key, kv.Value);
        }
    }

    private static (
        PlayersSnapshot Snapshot,
        PlayersIndex Index,
        Dictionary<string, string> EspnMap
    ) BuildSnapshotAndIndex(
        Dictionary<string, SleeperPlayer> raw,
        IPlayerSearchRanker ranker,
        ILogger logger
    )
    {
        // map for PlayersSnapshot (id -> PlayerDetail); search projects down to PlayerLite
        var details = new Dictionary<string, PlayerDetail>(raw.Count, StringComparer.Ordinal);
        // rank/index rows builder
        var rows = new List<PlayersIndex.Row>(raw.Count);
        // espn crosswalk
        var espnMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (id, p) in raw)
        {
            var full = !string.IsNullOrWhiteSpace(p.full_name)
                ? p.full_name!
                : $"{p.first_name} {p.last_name}".Trim();

            details[id] = new PlayerDetail(
                PlayerId: id,
                FullName: string.IsNullOrWhiteSpace(full) ? id : full,
                Position: p.position ?? "UNK",
                NflTeam: p.team ?? "FA",
                // SearchRank stays null here (as before); the index below ranks separately.
                SearchRank: null,
                InjuryStatus: p.injury_status,
                ByeWeek: null, // not in the bulk payload; see #36
                Age: p.age,
                YearsExperience: p.years_exp
            );

            if (!string.IsNullOrEmpty(p.espn_id))
            {
                espnMap[p.espn_id] = id;
            }

            // normalized forms for prefix index
            var fullNorm = ranker.Normalize(full ?? string.Empty);
            var last = ranker.ExtractLastName(full ?? string.Empty);
            var lastNorm = ranker.Normalize(last ?? string.Empty);

            // lower search_rank value means more popular; normalize null/0 → large number
            var sr = (p.search_rank is > 0) ? p.search_rank!.Value : int.MaxValue / 2;

            rows.Add(
                new PlayersIndex.Row(
                    SearchRank: sr,
                    PlayerId: id,
                    FullNameNorm: fullNorm,
                    LastNameNorm: lastNorm,
                    Position: p.position ?? "UNK",
                    Team: p.team ?? "FA"
                )
            );
        }

        var snapshot = new PlayersSnapshot(details);
        var index = new PlayersIndex(rows, logger);

        return (snapshot, index, espnMap);
    }

    // ----------------- helpers (storage & index) -----------------

    /// <summary>
    /// Handles file/network persistence for the Sleeper players payload + meta.
    /// </summary>
    private sealed class PlayersStore
    {
        private readonly SleeperStoreOptions _opts;
        private readonly ILogger _log;

        public PlayersStore(SleeperStoreOptions opts, ILogger log)
        {
            _opts = opts;
            _log = log;
        }

        internal (string payloadPath, string metaPath) Paths()
        {
            var payloadPath = Path.Combine(_opts.Directory, _opts.FileName);
            var metaPath = Path.Combine(_opts.Directory, _opts.MetaFileName);
            return (payloadPath, metaPath);
        }

        internal async Task<Dictionary<string, SleeperPlayer>> ReadPlayersAsync(
            Stream src,
            bool gzipped,
            CancellationToken ct
        )
        {
            Stream input = src;
            if (gzipped)
            {
                using var gzip = new GZipStream(src, CompressionMode.Decompress, leaveOpen: true);
                // Copy to memory so we can dispose gzip and keep reading safely
                using var ms = new MemoryStream();
                await gzip.CopyToAsync(ms, ct);
                ms.Position = 0;
                input = ms;
                return await JsonSerializer.DeserializeAsync<Dictionary<string, SleeperPlayer>>(
                        input,
                        new JsonSerializerOptions(JsonSerializerDefaults.Web),
                        ct
                    ) ?? new Dictionary<string, SleeperPlayer>();
            }

            return await JsonSerializer.DeserializeAsync<Dictionary<string, SleeperPlayer>>(
                    input,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web),
                    ct
                ) ?? new Dictionary<string, SleeperPlayer>();
        }

        internal async Task WritePayloadAsync(
            string payloadPath,
            Stream contentStream,
            bool compress,
            CancellationToken ct
        )
        {
            var tmp = payloadPath + ".tmp";
            await using (var fs = File.Create(tmp))
            {
                if (compress)
                {
                    using var gzip = new GZipStream(fs, CompressionLevel.Optimal, leaveOpen: true);
                    await contentStream.CopyToAsync(gzip, ct);
                }
                else
                {
                    await contentStream.CopyToAsync(fs, ct);
                }
            }

            if (File.Exists(payloadPath))
                File.Delete(payloadPath);
            File.Move(tmp, payloadPath);
        }

        internal async Task WriteMetaAsync(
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

        internal async Task<CatalogMeta> ReadMetaAsync(string metaPath, CancellationToken ct)
        {
            var json = await File.ReadAllTextAsync(metaPath, ct);
            return JsonSerializer.Deserialize<CatalogMeta>(json)
                ?? new CatalogMeta(null, DateTimeOffset.MinValue, 1);
        }

        internal sealed record CatalogMeta(
            string? Etag,
            DateTimeOffset LastUpdatedUtc,
            int FormatVersion
        );
    }

    /// <summary>
    /// Search-focused projection + prefix index with adaptive scoring filter.
    /// </summary>
    private sealed class PlayersIndex
    {
        // thresholds/tuning in one place for readability and future tweaks
        private static readonly SearchTuning Tuning = new();

        // immutable rows built at snapshot time
        private readonly Row[] _rows;

        // per-prefix cache → sorted/capped arrays of row indexes
        private readonly ConcurrentDictionary<string, int[]> _prefixIndex = new(
            StringComparer.Ordinal
        );

        private readonly ILogger _log;

        internal readonly record struct Row(
            int SearchRank,
            string PlayerId,
            string FullNameNorm,
            string LastNameNorm,
            string Position,
            string Team
        );

        public PlayersIndex(IEnumerable<Row> rows, ILogger log)
        {
            _rows = rows?.ToArray() ?? Array.Empty<Row>();
            _log = log;
        }

        public IReadOnlyList<PlayerLite> Search(
            string query,
            int limit,
            IPlayerSearchRanker ranker,
            PlayersSnapshot snapshot,
            ILogger log
        )
        {
            if (_rows.Length == 0)
                return Array.Empty<PlayerLite>();

            var qNorm = ranker.Normalize(query);
            if (string.IsNullOrWhiteSpace(qNorm) || qNorm.Length < Tuning.MinPrefixLen)
                return Array.Empty<PlayerLite>();

            // candidate + scoring pools
            var maxCandidates = Math.Max(limit * 20, Tuning.MaxCandidatesPerSearch);
            var poolSize = Math.Max(limit * Tuning.PoolPerLimitMultiplier, Tuning.PoolMin);
            var heap = new PriorityQueue<(PlayerLite Player, int Score, int SearchRank), int>();

            var tokens = qNorm.Split(
                ' ',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );

            // collect candidates from: whole query, first token, last token
            var wanted = new HashSet<int>();
            void AddPrefix(string pfx)
            {
                if (string.IsNullOrWhiteSpace(pfx) || pfx.Length < Tuning.MinPrefixLen)
                    return;
                foreach (var idx in GetOrCreatePrefixBucket(pfx))
                {
                    if (wanted.Count >= maxCandidates)
                        break;
                    wanted.Add(idx);
                }
            }

            AddPrefix(qNorm);
            if (tokens.Length > 1)
            {
                AddPrefix(tokens[0]);
                AddPrefix(tokens[^1]);
            }

            var total = wanted.Count;
            int scored = 0,
                dropped = 0;

            foreach (var idx in wanted)
            {
                ref readonly var row = ref _rows[idx];
                if (!snapshot.TryGet(row.PlayerId, out var lite))
                    continue;

                var score = ranker.Score(query, lite.FullName, lite.Position, lite.NflTeam);
                if (score == int.MinValue)
                    continue;

                heap.Enqueue((lite, score, row.SearchRank), score);
                scored++;
                if (heap.Count > poolSize)
                {
                    heap.Dequeue();
                    dropped++;
                }
            }

            if (heap.Count == 0)
                return Array.Empty<PlayerLite>();

            // drain + small sort
            var candidates = new List<(PlayerLite P, int Score, int Sr)>(heap.Count);
            while (heap.TryDequeue(out var elem, out var pri))
            {
                candidates.Add((elem.Player, pri, elem.SearchRank));
            }

            var ordered = candidates
                .OrderByDescending(p => p.Score)
                .ThenBy(p => p.Sr) // lower search_rank is more popular
                .ThenByDescending(p =>
                    !string.Equals(p.P.NflTeam, "FA", StringComparison.OrdinalIgnoreCase)
                )
                .ThenBy(p => p.P.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var bestScore = ordered[0].Score;

            // adaptive floor: stricter for very short queries
            var isShort = qNorm.Length < 3;
            var baseline = isShort ? Tuning.HardFloorShort : Tuning.HardFloorNormal;
            var bandTop = isShort ? Tuning.NearBestBandShort : Tuning.NearBestBandNormal;
            var floor = Math.Max(baseline, bestScore - bandTop);

            var filtered = ordered
                .Where(p => p.Score >= floor)
                .Take(Math.Max(1, limit))
                .Select(p => p.P)
                .ToArray();

            if (_log.IsEnabled(LogLevel.Debug))
            {
                _log.LogDebug(
                    "player-search q='{Query}' limit={Limit} cands={Total} pool={Pool} scored={Scored} dropped={Dropped} best={Best} floor={Floor} kept={Kept}",
                    query,
                    limit,
                    total,
                    poolSize,
                    scored,
                    dropped,
                    bestScore,
                    floor,
                    filtered.Length
                );
            }

            if (_log.IsEnabled(LogLevel.Trace))
            {
                var preview = ordered
                    .Take(5)
                    .Select(c =>
                        $"{c.P.FullName} [{c.P.Position}/{c.P.NflTeam}] score={c.Score} rank={c.Sr}"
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

        private int[] GetOrCreatePrefixBucket(string prefix)
        {
            if (_prefixIndex.TryGetValue(prefix, out var cached))
                return cached;

            // build: filter rows by full/last prefix, sort by search_rank, cap
            var list = new List<(int Idx, int Sr)>(256);
            for (int i = 0; i < _rows.Length; i++)
            {
                ref readonly var r = ref _rows[i];
                if (
                    r.FullNameNorm.StartsWith(prefix, StringComparison.Ordinal)
                    || r.LastNameNorm.StartsWith(prefix, StringComparison.Ordinal)
                )
                {
                    list.Add((i, r.SearchRank));
                    if (list.Count >= Tuning.PrefixCap * 2)
                        break; // soft stop
                }
            }

            list.Sort((a, b) => a.Sr.CompareTo(b.Sr)); // more popular first
            var result = list.Take(Tuning.PrefixCap).Select(t => t.Idx).ToArray();

            if (_log.IsEnabled(LogLevel.Trace))
            {
                _log.LogTrace(
                    "player-search built prefix '{Prefix}': {Found} → {Kept} rows",
                    prefix,
                    list.Count,
                    result.Length
                );
            }

            _prefixIndex[prefix] = result;
            return result;
        }
    }

    /// <summary>
    /// Centralized, self-documenting search thresholds.
    /// </summary>
    private sealed record SearchTuning(
        int MinPrefixLen = 2,
        int PrefixCap = 600,
        int MaxCandidatesPerSearch = 120,
        int PoolPerLimitMultiplier = 6,
        int PoolMin = 48,
        int HardFloorShort = 85,
        int HardFloorNormal = 70,
        int NearBestBandShort = 10,
        int NearBestBandNormal = 15
    );
}
