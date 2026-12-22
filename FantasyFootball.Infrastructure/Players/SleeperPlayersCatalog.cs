using System.Collections.Concurrent;
using System.Net.Http.Headers;
using FantasyFootball.Application.Players;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Players;

public sealed class SleeperPlayersCatalog : IPlayersCatalog, IDisposable
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<SleeperPlayersCatalog> _log;
    private readonly IPlayerSearchRanker _ranker;
    private readonly SleeperStoreOptions _opts;

    // lifecycle
    private readonly SemaphoreSlim _gate = new(1, 1);

    // One load (players, search index, id maps) swapped in whole, so a reader never combines
    // parts of two loads.
    private volatile LoadedPlayersCatalog? _loaded;
    private volatile string? _etag; // last known players etag

    // store handles disk/network mechanics
    private readonly SleeperPlayersStore _store;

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
        _store = new SleeperPlayersStore(_opts);
    }

    // The DI container disposes this singleton at host shutdown.
    public void Dispose() => _gate.Dispose();

    // ------------ IPlayersCatalog ------------

    public async Task WarmAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            await WarmUnderGateAsync(ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<PlayersSnapshot> GetSnapshotAsync(CancellationToken ct = default) =>
        (await GetLoadedAsync(ct).ConfigureAwait(false)).Players;

    /// <summary>The players and id lookups of the current load, loading the catalog first if needed.</summary>
    public async Task<LoadedPlayersCatalog> GetLoadedAsync(CancellationToken ct = default)
    {
        if (_loaded is not null)
            return _loaded;

        await _gate.WaitAsync(ct);
        try
        {
            if (_loaded is not null)
                return _loaded;

            await WarmUnderGateAsync(ct);
            return _loaded ?? LoadedPlayersCatalog.Empty;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// The current load without awaiting one: empty until the catalog has loaded (startup warmup
    /// fills it), for synchronous callers.
    /// </summary>
    public LoadedPlayersCatalog Loaded => _loaded ?? LoadedPlayersCatalog.Empty;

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
            var meta = await SleeperPlayersStore.ReadMetaAsync(metaPath, ct);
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
        var loaded = await GetLoadedAsync(ct).ConfigureAwait(false);
        var snapshot = loaded.Players;
        var index = loaded.Index;
        if (string.IsNullOrWhiteSpace(query) || snapshot.Count == 0)
        {
            return Array.Empty<PlayerLite>();
        }

        return index.Search(query, limit, _ranker, snapshot);
    }

    public async Task RefreshAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            await RefreshUnderGateAsync(force: true, ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    // ------------ internal mechanics ------------
    // *UnderGateAsync methods require the caller to hold _gate; they never take it, because
    // SemaphoreSlim is not reentrant (#110).

    private async Task WarmUnderGateAsync(CancellationToken ct)
    {
        Directory.CreateDirectory(_opts.Directory);

        var (payloadPath, metaPath) = _store.Paths();

        // If file exists and is fresh enough, just load it to memory
        if (File.Exists(payloadPath) && File.Exists(metaPath))
        {
            var meta = await SleeperPlayersStore.ReadMetaAsync(metaPath, ct);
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

        await RefreshUnderGateAsync(force: false, ct);
    }

    private async Task RefreshUnderGateAsync(bool force, CancellationToken ct)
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
            await SleeperPlayersStore.WriteMetaAsync(metaPath, _etag, DateTimeOffset.UtcNow, ct);
            // Cold start with a stale file: the disk payload is current but not yet in memory.
            if (_loaded is null)
            {
                await LoadSnapshotAsync(payloadPath, ct);
            }
            return;
        }

        res.EnsureSuccessStatusCode();
        var newEtag = res.Headers.ETag?.Tag;

        await using var src = await res.Content.ReadAsStreamAsync(ct);
        await SleeperPlayersStore.WritePayloadAsync(payloadPath, src, _opts.Compressed, ct);
        await SleeperPlayersStore.WriteMetaAsync(metaPath, newEtag, DateTimeOffset.UtcNow, ct);

        _etag = newEtag;

        _log.LogInformation("players catalog refreshed (etag={Etag})", _etag);

        await LoadSnapshotAsync(payloadPath, ct);
    }

    private async Task LoadSnapshotAsync(string payloadPath, CancellationToken ct)
    {
        await using var fs = File.OpenRead(payloadPath);
        var raw = await SleeperPlayersStore.ReadPlayersAsync(fs, _opts.Compressed, ct);

        // Build the whole load into locals, then swap it in with one write
        var built = SleeperPlayersSnapshotBuilder.Build(raw, _ranker, _log);

        _loaded = new LoadedPlayersCatalog(
            built.Snapshot,
            built.Index,
            built.EspnMap,
            built.SportradarMap
        );
    }
}
