using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using FantasyFootball.Application.Abstractions;
using Microsoft.Extensions.Caching.Memory;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// A league's website metadata (mSettings, mTeam, mTeamOwners), read once and kept in memory and on
/// disk, as one <see cref="EspnLeagueView"/>. The raw read stays on <see cref="IEspnClient"/>;
/// this owns what is kept and when it is read again.
/// </summary>
public sealed class EspnLeagueMetadata
{
    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true };

    // A disk entry is trusted for 7 days.
    private static readonly TimeSpan DiskLifetime = TimeSpan.FromDays(7);

    // Raised when what a kept file means changes. 2: a team's name is its full name.
    private const int DiskVersion = 2;

    private readonly IEspnClient _client;
    private readonly IMemoryCache _cache;
    private readonly string _cacheDir;

    public EspnLeagueMetadata(IEspnClient client, IMemoryCache cache, IAppDataPathProvider paths)
    {
        _client = client;
        _cache = cache;
        _cacheDir = Path.Combine(paths.GetDataDirectory(), "espn", "leagues");
        Directory.CreateDirectory(_cacheDir);
    }

    /// <summary>
    /// The league's view from memory, then disk, then a fresh read. Throws when the fresh read
    /// fails; each caller decides what a failed read means to it (docs/adr/0004).
    /// </summary>
    public async Task<EspnLeagueView> GetAsync(int season, string leagueId, CancellationToken ct)
    {
        var cacheKey = ("espn:league-view", season, leagueId);

        if (_cache.TryGetValue(cacheKey, out EspnLeagueView? cached) && cached is not null)
        {
            return cached;
        }

        var path = Path.Combine(_cacheDir, $"{season}-{leagueId}-website.json");
        if (await ReadDiskAsync(path, ct) is { } fromDisk)
        {
            Remember(cacheKey, fromDisk);
            return fromDisk;
        }

        var site = await _client.GetLeagueWebsiteAsync(season, leagueId, ct);
        var view = EspnLeagueView.From(site);
        Remember(cacheKey, view);
        await WriteDiskAsync(path, season, leagueId, view, ct);
        return view;
    }

    private void Remember(object key, EspnLeagueView view) =>
        _cache.Set(
            key,
            view,
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1),
                SlidingExpiration = TimeSpan.FromHours(6),
            }
        );

    private static async Task<EspnLeagueView?> ReadDiskAsync(string path, CancellationToken ct)
    {
        if (!File.Exists(path))
            return null;
        try
        {
            var json = await File.ReadAllTextAsync(path, ct);
            var disk = JsonSerializer.Deserialize<DiskEntry>(json);
            return IsUsable(disk) ? disk.ToView() : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null; // unreadable: fetch fresh
        }
    }

    private static async Task WriteDiskAsync(
        string path,
        int season,
        string leagueId,
        EspnLeagueView view,
        CancellationToken ct
    )
    {
        try
        {
            var json = JsonSerializer.Serialize(
                DiskEntry.From(season, leagueId, view),
                IndentedJson
            );
            await File.WriteAllTextAsync(path, json, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        { /* non-fatal */
        }
    }

    // A file of another version, or without resolved teams or lineup slot counts, or with a team
    // missing its name, owner name or SWIDs, is refetched rather than read.
    private static bool IsUsable([NotNullWhen(true)] DiskEntry? disk) =>
        disk is { Version: DiskVersion, Teams: not null, LineupSlotCounts: not null }
        && disk.Teams.Values.All(t =>
            t is { Name: not null, OwnerName: not null, OwnerSwids: not null }
        )
        && (DateTimeOffset.UtcNow - disk.FetchedAtUtc) < DiskLifetime;

    // What is written to disk and read back.
    internal sealed class DiskEntry
    {
        public int Version { get; set; } // 0 in a file written before it was kept
        public int Season { get; set; }
        public string LeagueId { get; set; } = "";
        public Dictionary<string, DiskTeam>? Teams { get; set; } // "1".."N"; null in an old file
        public Dictionary<string, int>? LineupSlotCounts { get; set; }
        public DateTimeOffset FetchedAtUtc { get; set; } = DateTimeOffset.UtcNow;

        internal static DiskEntry From(int season, string leagueId, EspnLeagueView view) =>
            new()
            {
                Version = DiskVersion,
                Season = season,
                LeagueId = leagueId,
                Teams = view.Teams.ToDictionary(
                    kv => kv.Key.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    kv => new DiskTeam
                    {
                        Name = kv.Value.Name,
                        OwnerName = kv.Value.OwnerName,
                        OwnerSwids = [.. kv.Value.OwnerSwids],
                    }
                ),
                LineupSlotCounts = view.LineupSlotCounts?.ToDictionary(
                    kv => kv.Key,
                    kv => kv.Value
                ),
            };

        internal EspnLeagueView ToView() =>
            new(
                (Teams ?? [])
                    .Where(kv => int.TryParse(kv.Key, out _))
                    .ToDictionary(
                        kv => int.Parse(kv.Key, System.Globalization.CultureInfo.InvariantCulture),
                        kv => new EspnTeamInfo(
                            kv.Value.Name,
                            kv.Value.OwnerName,
                            kv.Value.OwnerSwids
                        )
                    ),
                LineupSlotCounts
            );
    }

    internal sealed class DiskTeam
    {
        public string Name { get; set; } = "";
        public string OwnerName { get; set; } = "";
        public string[] OwnerSwids { get; set; } = [];
    }
}
