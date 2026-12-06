using System.IO.Compression;
using System.Text.Json;
using FantasyFootball.Infrastructure.Providers.Sleeper;

namespace FantasyFootball.Infrastructure.Players;

/// <summary>
/// Handles file/network persistence for the Sleeper players payload + meta.
/// </summary>
internal sealed class SleeperPlayersStore
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);
    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true };

    private readonly SleeperStoreOptions _opts;

    public SleeperPlayersStore(SleeperStoreOptions opts)
    {
        _opts = opts;
    }

    internal (string payloadPath, string metaPath) Paths()
    {
        var payloadPath = Path.Combine(_opts.Directory, _opts.FileName);
        var metaPath = Path.Combine(_opts.Directory, _opts.MetaFileName);
        return (payloadPath, metaPath);
    }

    internal static async Task<Dictionary<string, SleeperPlayer>> ReadPlayersAsync(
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
                    WebJson,
                    ct
                ) ?? new Dictionary<string, SleeperPlayer>();
        }

        return await JsonSerializer.DeserializeAsync<Dictionary<string, SleeperPlayer>>(
                input,
                WebJson,
                ct
            ) ?? new Dictionary<string, SleeperPlayer>();
    }

    internal static async Task WritePayloadAsync(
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

    internal static async Task WriteMetaAsync(
        string metaPath,
        string? etag,
        DateTimeOffset when,
        CancellationToken ct
    )
    {
        var meta = new CatalogMeta(etag, when, FormatVersion: 1);
        var json = JsonSerializer.Serialize(meta, IndentedJson);
        await File.WriteAllTextAsync(metaPath, json, ct);
    }

    internal static async Task<CatalogMeta> ReadMetaAsync(string metaPath, CancellationToken ct)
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
