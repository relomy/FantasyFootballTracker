using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Providers.Espn;

public sealed partial class EspnApiClient : IEspnClient
{
    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true };

    private readonly HttpClient _http;
    private readonly IMemoryCache _cache;
    private readonly string _cacheDir;
    private readonly JsonSerializerOptions? _jsonOptions;

    public EspnApiClient(
        IHttpClientFactory httpFactory,
        IMemoryCache cache,
        IAppDataPathProvider paths,
        JsonSerializerOptions? json = null
    )
    {
        _http = httpFactory.CreateClient("espn");
        _cache = cache;

        var baseDir = Path.Combine(paths.GetDataDirectory(), "espn", "leagues");
        Directory.CreateDirectory(baseDir);
        _cacheDir = baseDir;

        _jsonOptions = json ?? new JsonSerializerOptions(JsonSerializerDefaults.Web);
    }

    public async Task<EspnLeague> GetLeagueAsync(int season, string leagueId, CancellationToken ct)
    {
        var url = $"apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}";

        var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);

        response.EnsureSuccessStatusCode(); // throws if not 2xx

        var league = await response.Content.ReadFromJsonAsync<EspnLeague>(cancellationToken: ct);

        if (league is null)
        {
            return new EspnLeague { Id = int.TryParse(leagueId, out var id) ? id : 0 };
        }

        return league;
    }

    public async Task<List<EspnTransaction>> GetWaiversAsync(
        int season,
        string leagueId,
        int? scoringPeriodId,
        CancellationToken ct
    )
    {
        // ESPN's "mTransactions2" view scopes to recent/current activity unless scoringPeriodId
        // is supplied, in which case it filters server-side to that scoring period.
        var url =
            $"apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}?view=mTransactions2";
        if (scoringPeriodId is int sp)
        {
            url += $"&scoringPeriodId={sp}";
        }

        using var res = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        res.EnsureSuccessStatusCode();

        await using var stream = await res.Content.ReadAsStreamAsync(ct);
        var envelope = await JsonSerializer.DeserializeAsync<EspnTransactionsEnvelope>(
            stream,
            _jsonOptions,
            ct
        );

        return envelope?.Transactions ?? [];
    }

    public async Task<IReadOnlyList<EspnTeamRoster>> GetRostersAsync(
        int season,
        string leagueId,
        CancellationToken ct
    )
    {
        // load website metadata (owners + team abbrevs) from cache/disk/network
        var site = await GetLeagueWebsiteAsync(season, leagueId, ct);
        var espnMemberBySwid = BuildMemberLookup(site);
        var teamMeta = BuildTeamMetaLookup(site);

        var url =
            $"apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}?view=mRoster&view=mTeam";
        using var res = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        res.EnsureSuccessStatusCode();

        await using var stream = await res.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var root = doc.RootElement;

        // A missing or malformed teams array is a failed load, never a league with no teams
        // (docs/adr/0004); EspnProvider turns this into ProviderUnavailableException.
        if (
            !root.TryGetProperty("teams", out var teamsNode)
            || teamsNode.ValueKind != JsonValueKind.Array
        )
        {
            throw new JsonException(
                $"ESPN mRoster payload for league {leagueId} has no teams array."
            );
        }

        var output = new List<EspnTeamRoster>(teamsNode.GetArrayLength());

        foreach (var teamNode in teamsNode.EnumerateArray())
        {
            output.Add(ParseTeamRoster(teamNode, teamMeta, espnMemberBySwid));
        }

        return output;
    }

    private static Dictionary<string, EspnMember?> BuildMemberLookup(EspnLeagueWebsite? site) =>
        (site?.Members ?? Array.Empty<EspnMember>())
            .Where(m => !string.IsNullOrWhiteSpace(m.Id))
            .GroupBy(m => m.Id!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.FirstOrDefault(), StringComparer.OrdinalIgnoreCase);

    private static Dictionary<int, (string Abbrev, string[] Owners)> BuildTeamMetaLookup(
        EspnLeagueWebsite? site
    ) =>
        (site?.Teams ?? Array.Empty<EspnTeamStub>())
            .Where(t => t.Id != 0)
            .ToDictionary(
                t => t.Id,
                t =>
                    (
                        Abbrev: string.IsNullOrWhiteSpace(t.Abbrev) ? $"Team {t.Id}" : t.Abbrev,
                        Owners: (t.Owners ?? Array.Empty<string>())
                            .OfType<string>()
                            .Where(o => !string.IsNullOrWhiteSpace(o))
                            .ToArray()
                    )
            );

    private static EspnTeamRoster ParseTeamRoster(
        JsonElement teamNode,
        Dictionary<int, (string Abbrev, string[] Owners)> teamMeta,
        Dictionary<string, EspnMember?> espnMemberBySwid
    )
    {
        var teamId = teamNode.TryGetProperty("id", out var idNode) ? idNode.GetInt32() : 0;
        var (teamName, ownerName, ownerSwids) = ResolveTeamOwnerInfo(
            teamId,
            teamMeta,
            espnMemberBySwid
        );

        var team = new EspnTeamRoster
        {
            TeamId = teamId.ToString(CultureInfo.InvariantCulture),
            TeamName = !string.IsNullOrWhiteSpace(teamName) ? teamName : $"Team {teamId}",
            Owner = ownerName,
            OwnerSwids = ownerSwids,
        };

        team.Players.AddRange(ParseRosterPlayers(teamNode));

        ApplyOverallRecord(team, teamNode);

        return team;
    }

    // record.overall from the mTeam half of the roster read; any missing level leaves values null.
    private static void ApplyOverallRecord(EspnTeamRoster team, JsonElement teamNode)
    {
        if (!TryGetObject(teamNode, "record", out var record))
            return;
        if (!TryGetObject(record, "overall", out var overall))
            return;

        team.Wins = ReadInt(overall, "wins");
        team.Losses = ReadInt(overall, "losses");
        team.Ties = ReadInt(overall, "ties");
        team.PointsFor = ReadDecimal(overall, "pointsFor");
    }

    private static bool TryGetObject(JsonElement node, string name, out JsonElement value) =>
        node.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Object;

    private static int? ReadInt(JsonElement node, string name) =>
        node.TryGetProperty(name, out var v)
        && v.ValueKind == JsonValueKind.Number
        && v.TryGetInt32(out var i)
            ? i
            : null;

    private static decimal? ReadDecimal(JsonElement node, string name) =>
        node.TryGetProperty(name, out var v)
        && v.ValueKind == JsonValueKind.Number
        && v.TryGetDecimal(out var d)
            ? d
            : null;

    // look up team abbrev + owner SWIDs + first owner name from the website metadata
    private static (string TeamName, string OwnerName, string[] OwnerSwids) ResolveTeamOwnerInfo(
        int teamId,
        Dictionary<int, (string Abbrev, string[] Owners)> teamMeta,
        Dictionary<string, EspnMember?> espnMemberBySwid
    )
    {
        if (!teamMeta.TryGetValue(teamId, out var meta))
        {
            return ($"Team {teamId}", "", Array.Empty<string>());
        }

        string ownerName = "";
        if (meta.Owners.Length > 0 && espnMemberBySwid.TryGetValue(meta.Owners[0], out var disp))
        {
            ownerName = $"{disp?.FirstName} {disp?.LastName}" ?? disp?.DisplayName ?? "";
        }

        return (meta.Abbrev, ownerName, meta.Owners); // already filtered to non-blank SWIDs
    }

    private static List<EspnRosterPlayer> ParseRosterPlayers(JsonElement teamNode)
    {
        var players = new List<EspnRosterPlayer>();

        if (
            !teamNode.TryGetProperty("roster", out var rosterEl)
            || !rosterEl.TryGetProperty("entries", out var entriesEl)
            || entriesEl.ValueKind != JsonValueKind.Array
        )
        {
            return players;
        }

        foreach (var entryEl in entriesEl.EnumerateArray())
        {
            var player = ParseRosterPlayer(entryEl);
            if (player is not null)
            {
                players.Add(player);
            }
        }

        return players;
    }

    private static EspnRosterPlayer? ParseRosterPlayer(JsonElement entryEl)
    {
        if (!entryEl.TryGetProperty("playerPoolEntry", out var ppeEl))
        {
            return null;
        }

        if (!ppeEl.TryGetProperty("player", out var playerEl))
        {
            return null;
        }

        var espnId = playerEl.TryGetProperty("id", out var id2)
            ? id2.GetInt64().ToString(CultureInfo.InvariantCulture)
            : "";
        if (string.IsNullOrWhiteSpace(espnId))
        {
            return null;
        }

        var fullName = playerEl.TryGetProperty("fullName", out var fn) ? fn.GetString() ?? "" : "";
        var posId = playerEl.TryGetProperty("defaultPositionId", out var pos) ? pos.GetInt32() : 0;
        var teamIdNfl = playerEl.TryGetProperty("proTeamId", out var pt) ? pt.GetInt32() : -1;

        return new EspnRosterPlayer
        {
            EspnId = espnId,
            FullName = fullName,
            Position = MapEspnPosition(posId),
            ProTeam = MapEspnProTeam(teamIdNfl),
            LineupSlotId = ParseLineupSlotId(entryEl),
        };
    }

    private static int? ParseLineupSlotId(JsonElement entryEl) =>
        entryEl.TryGetProperty("lineupSlotId", out var slotEl)
        && slotEl.ValueKind == JsonValueKind.Number
        && slotEl.TryGetInt32(out var slotId)
            ? slotId
            : null;

    // Minimal mappings (extend as needed)
    internal static string MapEspnPosition(int id) =>
        id switch
        {
            1 => "QB",
            2 => "RB",
            3 => "WR",
            4 => "TE",
            5 => "K",
            16 => "DST", // Team defense
            6 => "DL", // IDP
            7 => "LB",
            8 => "DB",
            _ => "UNK",
        };

    internal static IReadOnlyDictionary<int, string> ProTeamAbbrevsById { get; } =
        new Dictionary<int, string>
        {
            [1] = "ATL",
            [2] = "BUF",
            [3] = "CHI",
            [4] = "CIN",
            [5] = "CLE",
            [6] = "DAL",
            [7] = "DEN",
            [8] = "DET",
            [9] = "GB",
            [10] = "TEN", // (old HOU Oilers mapping in some old payloads)
            [11] = "IND",
            [12] = "KC",
            [13] = "LV", // Raiders
            [14] = "LAR",
            [15] = "MIA",
            [16] = "MIN",
            [17] = "NE",
            [18] = "NO",
            [19] = "NYG",
            [20] = "NYJ",
            [21] = "PHI",
            [22] = "ARI",
            [23] = "PIT",
            [24] = "LAC",
            [25] = "SF",
            [26] = "SEA",
            [27] = "TB",
            [28] = "WSH",
            [29] = "CAR",
            [30] = "JAX",
            [33] = "BAL",
            [34] = "HOU",
            [35] = "CLE", // sometimes used for CLE in certain feeds
        };

    internal static string MapEspnProTeam(int id) => ProTeamAbbrevsById.GetValueOrDefault(id, "FA");

    private string CachePath(int season, string leagueId) =>
        Path.Combine(_cacheDir, $"{season}-{leagueId}-website.json");

    public async Task<EspnLeagueWebsite?> GetLeagueWebsiteAsync(
        int season,
        string leagueId,
        CancellationToken ct
    )
    {
        var cacheKey = ($"espn:website", season, leagueId);

        // 1) memory
        if (_cache.TryGetValue(cacheKey, out EspnLeagueWebsiteCache? cached) && cached is not null)
        {
            return ToWebsiteModel(cached);
        }

        // 2) disk
        var path = CachePath(season, leagueId);
        if (File.Exists(path))
        {
            try
            {
                var json = await File.ReadAllTextAsync(path, ct);
                var disk = JsonSerializer.Deserialize<EspnLeagueWebsiteCache>(json);
                if (IsUsable(disk))
                {
                    _cache.Set(
                        cacheKey,
                        disk,
                        new MemoryCacheEntryOptions
                        {
                            AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1),
                            SlidingExpiration = TimeSpan.FromHours(6),
                        }
                    );
                    return ToWebsiteModel(disk);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            { /* ignore; fetch fresh */
            }
        }

        // 3) fetch fresh
        var url =
            $"apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}?view=mSettings&view=mTeam&view=mTeamOwners";
        var res = await _http.GetAsync(url, ct);
        res.EnsureSuccessStatusCode();

        var site =
            await res.Content.ReadFromJsonAsync<EspnLeagueWebsite>(cancellationToken: ct)
            ?? new EspnLeagueWebsite();

        var cache = BuildCachePayload(season, leagueId, site);

        // set memory
        _cache.Set(
            cacheKey,
            cache,
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1),
                SlidingExpiration = TimeSpan.FromHours(6),
            }
        );

        // write disk
        try
        {
            var json = JsonSerializer.Serialize(cache, IndentedJson);
            await File.WriteAllTextAsync(path, json, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        { /* non-fatal */
        }

        return site;
    }

    // A disk entry is trusted for 7 days, unless it was written before lineup slot counts were
    // kept: that one is refetched rather than hiding them for a week.
    private static bool IsUsable([NotNullWhen(true)] EspnLeagueWebsiteCache? disk) =>
        disk is not null
        && disk.LineupSlotCounts is not null
        && (DateTimeOffset.UtcNow - disk.FetchedAtUtc) < TimeSpan.FromDays(7);

    private static EspnLeagueWebsite ToWebsiteModel(EspnLeagueWebsiteCache c) =>
        new()
        {
            Id = int.TryParse(c.LeagueId, out var lid) ? lid : (int?)null,
            SeasonId = c.Season,
            Settings = new EspnSettings
            {
                Name = c.LeagueName,
                RosterSettings = new EspnRosterSettings { LineupSlotCounts = c.LineupSlotCounts },
            },
            Members = c
                .SwidToEspnMember.Select(kv => new EspnMember
                {
                    Id = kv.Key,
                    DisplayName = kv.Value.DisplayName,
                    FirstName = kv.Value.FirstName,
                    LastName = kv.Value.LastName,
                })
                .ToArray(),
            Teams = c
                .TeamMeta.Select(kv => new EspnTeamStub
                {
                    Id = int.TryParse(kv.Key, out var tid) ? tid : 0,
                    Abbrev = kv.Value.TeamAbbrev, // NOTE: TeamAbbrev, not Abbrev
                    Owners = kv.Value.Owners ?? Array.Empty<string>(),
                })
                .ToArray(),
        };

    private static EspnLeagueWebsiteCache BuildCachePayload(
        int season,
        string leagueId,
        EspnLeagueWebsite site
    )
    {
        var cache = new EspnLeagueWebsiteCache
        {
            Season = season,
            LeagueId = leagueId,
            LeagueName = site.Settings?.Name ?? "",
            LineupSlotCounts = site.LineupSlotCounts,
            FetchedAtUtc = DateTimeOffset.UtcNow,
        };

        // SWID → DisplayName
        if (site.Members is { Length: > 0 })
        {
            foreach (
                var m in site.Members.Where(m =>
                    !string.IsNullOrWhiteSpace(m.Id) && !string.IsNullOrWhiteSpace(m.DisplayName)
                )
            )
            {
                cache.SwidToEspnMember[m.Id!] = m;
            }
        }

        // TeamId → TeamMeta (abbrev + owners + owner names)
        if (site.Teams is { Length: > 0 })
        {
            foreach (var t in site.Teams)
            {
                var owners = (t.Owners ?? Array.Empty<string>())
                    .OfType<string>()
                    .Where(o => !string.IsNullOrWhiteSpace(o))
                    .ToArray();

                var ownerNames = owners.Select(swid => ResolveOwnerName(cache, swid)).ToArray();

                cache.TeamMeta[t.Id.ToString(CultureInfo.InvariantCulture)] = new TeamMeta
                {
                    TeamAbbrev = t.Abbrev ?? $"Team {t.Id}",
                    Owners = owners,
                    OwnerNames = ownerNames,
                };
            }
        }

        return cache;
    }

    private static string ResolveOwnerName(EspnLeagueWebsiteCache cache, string swid)
    {
        if (!cache.SwidToEspnMember.TryGetValue(swid, out var member))
        {
            return swid;
        }

        return !string.IsNullOrEmpty(member.LastName)
            ? $"{member.FirstName} {member.LastName}"
            : member.DisplayName ?? swid;
    }

    // What you write/read to disk
    public sealed class EspnLeagueWebsiteCache
    {
        public int Season { get; set; }
        public string LeagueId { get; set; } = "";
        public string LeagueName { get; set; } = "";
        public Dictionary<string, EspnMember> SwidToEspnMember { get; set; } = new();
        public Dictionary<string, TeamMeta> TeamMeta { get; set; } = new(); // "1".."N"

        // Lineup slot id -> count. Null in files written before it was kept, or when ESPN sent none.
        public Dictionary<string, int>? LineupSlotCounts { get; set; }
        public DateTimeOffset FetchedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    }

    // Value for TeamMeta dictionary
    public sealed class TeamMeta
    {
        public string TeamAbbrev { get; set; } = "";
        public string[] Owners { get; set; } = Array.Empty<string>(); // SWIDs
        public string[] OwnerNames { get; set; } = Array.Empty<string>(); // Resolved via SwidToDisplayName
    }
}
