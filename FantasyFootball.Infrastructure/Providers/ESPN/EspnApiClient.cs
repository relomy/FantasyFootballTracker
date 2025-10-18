using System.Net.Http.Json;
using System.Text.Json;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.Espn;

public sealed class EspnApiClient : IEspnClient
{
    private readonly HttpClient _http;
    private readonly EspnOptions _opts;
    private readonly IMemoryCache _cache;
    private readonly ILogger<EspnApiClient> _logger;
    private readonly string _cacheDir;

    public EspnApiClient(
        IHttpClientFactory httpFactory,
        IOptions<EspnOptions> options,
        IMemoryCache cache,
        IAppDataPathProvider paths,
        ILogger<EspnApiClient> logger
    )
    {
        _http = httpFactory.CreateClient("espn");
        _opts = options.Value;
        _cache = cache;
        _logger = logger;

        var baseDir = Path.Combine(paths.GetDataDirectory(), "espn", "leagues");
        Directory.CreateDirectory(baseDir);
        _cacheDir = baseDir;
    }

    public async Task<EspnLeague> GetLeagueAsync(int season, string leagueId, CancellationToken ct)
    {
        var url =
            $"https://lm-api-reads.fantasy.espn.com/apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}";

        var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);

        response.EnsureSuccessStatusCode(); // throws if not 2xx

        var league = await response.Content.ReadFromJsonAsync<EspnLeague>(cancellationToken: ct);

        if (league is null)
        {
            return new EspnLeague { Id = int.TryParse(leagueId, out var id) ? id : 0 };
        }

        return league;
    }

    public async Task<IReadOnlyList<EspnWaiver>> GetWaiversAsync(
        int season,
        string leagueId,
        CancellationToken ct
    )
    {
        // Transactions (including waivers) generally show up under this view.
        // We request headers first so very large payloads don’t have to buffer before we can start reading.
        var url =
            $"https://lm-api-reads.fantasy.espn.com/apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}?view=mTransactions2";

        using var res = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        res.EnsureSuccessStatusCode();

        var str = await res.Content.ReadAsStringAsync(ct);

        await using var stream = await res.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var root = doc.RootElement;

        if (
            !root.TryGetProperty("transactions", out var txArr)
            || txArr.ValueKind != JsonValueKind.Array
        )
        {
            return Array.Empty<EspnWaiver>();
        }

        var list = new List<EspnWaiver>(Math.Min(txArr.GetArrayLength(), 256));

        static DateTimeOffset? FromEpochMs(JsonElement el)
        {
            if (el.ValueKind == JsonValueKind.Number)
            {
                try
                {
                    return DateTimeOffset.FromUnixTimeMilliseconds(el.GetInt64()).UtcDateTime;
                }
                catch { }
            }
            return null;
        }

        foreach (var tx in txArr.EnumerateArray())
        {
            var type = tx.TryGetProperty("type", out var tEl) ? tEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(type))
            {
                continue;
            }

            var typeU = type!.ToUpperInvariant();
            var isWaiver = typeU == "WAIVER";
            var isFreeAgent = typeU == "FREEAGENT";
            if (!isWaiver && !isFreeAgent)
            {
                continue; // skip ROSTER, TRADE_*, etc.
            }

            // Pull ADD/DROP legs
            if (
                !tx.TryGetProperty("items", out var itemsEl)
                || itemsEl.ValueKind != JsonValueKind.Array
            )
            {
                continue;
            }

            string? espnId = null;
            string? toTeamId = null;
            string? fromTeamId = null;

            foreach (var item in itemsEl.EnumerateArray())
            {
                var legType = item.TryGetProperty("type", out var lt) ? lt.GetString() : null;
                if (string.Equals(legType, "ADD", StringComparison.OrdinalIgnoreCase))
                {
                    if (item.TryGetProperty("playerId", out var pid))
                    {
                        espnId = pid.GetInt64().ToString();
                    }

                    if (item.TryGetProperty("toTeamId", out var tt))
                    {
                        toTeamId = tt.GetInt32().ToString();
                    }
                    // we only need the first ADD leg
                    break;
                }
            }

            if (string.IsNullOrWhiteSpace(espnId))
            {
                continue; // no player identified
            }

            // Optional DROP leg for fromTeam
            foreach (var item in itemsEl.EnumerateArray())
            {
                var legType = item.TryGetProperty("type", out var lt) ? lt.GetString() : null;
                if (!string.Equals(legType, "DROP", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (item.TryGetProperty("fromTeamId", out var ft))
                {
                    fromTeamId = ft.GetInt32().ToString();
                    break;
                }
            }

            // If toTeamId not present on item, fall back to tx.teamId
            if (string.IsNullOrWhiteSpace(toTeamId) && tx.TryGetProperty("teamId", out var txTeam))
            {
                toTeamId = txTeam.GetInt32().ToString();
            }

            // Bid and type inference
            int? bid = null;
            if (
                tx.TryGetProperty("bidAmount", out var bidEl)
                && bidEl.ValueKind == JsonValueKind.Number
            )
            {
                bid = bidEl.GetInt32();
            }

            var waiverType = isWaiver
                ? (bid.HasValue && bid.Value > 0 ? EspnWaiverType.FAAB : EspnWaiverType.Priority)
                : EspnWaiverType.FreeAgent;

            // Status mapping (EXECUTED, PENDING, FAILED_*, CANCELLED…)
            var status = EspnWaiverStatus.Unknown;
            if (tx.TryGetProperty("status", out var stEl))
            {
                var s = stEl.GetString() ?? "";
                var su = s.ToUpperInvariant();
                if (su.Contains("EXECUT"))
                {
                    status = EspnWaiverStatus.Executed;
                }
                else if (su.Contains("PEND"))
                {
                    status = EspnWaiverStatus.Pending;
                }
                else if (su.Contains("FAIL"))
                {
                    status = EspnWaiverStatus.Failed;
                }
                else if (su.Contains("CANCEL"))
                {
                    status = EspnWaiverStatus.Cancelled;
                }
            }

            // Timestamps (pick the best available)
            DateTimeOffset? executedAt = null;
            if (tx.TryGetProperty("processDate", out var pd))
            {
                executedAt = FromEpochMs(pd);
            }

            if (executedAt is null && tx.TryGetProperty("executionDate", out var ed))
            {
                executedAt = FromEpochMs(ed);
            }

            if (executedAt is null && tx.TryGetProperty("proposedDate", out var pr))
            {
                executedAt = FromEpochMs(pr);
            }

            list.Add(
                new EspnWaiver
                {
                    EspnId = espnId,
                    // The transactions payload here doesn’t include nested player details; leave these null.
                    FullName = null,
                    Position = null,
                    ProTeam = null,
                    FromTeamId = fromTeamId,
                    ToTeamId = toTeamId,
                    Type = waiverType,
                    Status = status,
                    Bid = bid,
                    ExecutedAtUtc = executedAt,
                }
            );
        }

        return list;
    }

    public async Task<IReadOnlyList<EspnTeamRoster>> GetRostersAsync(
        int season,
        string leagueId,
        CancellationToken ct
    )
    {
        // load website metadata (owners + team abbrevs) from cache/disk/network
        var site = await GetLeagueWebsiteAsync(season, leagueId, ct);

        // SWID -> display name
        var espnMemberBySwid = (site?.Members ?? Array.Empty<EspnMember>())
            .Where(m => !string.IsNullOrWhiteSpace(m.Id))
            .GroupBy(m => m.Id!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.FirstOrDefault(), StringComparer.OrdinalIgnoreCase);

        // TeamId -> (Abbrev, Owners[])
        var teamMeta = (site?.Teams ?? Array.Empty<EspnTeamStub>())
            .Where(t => t.Id != 0)
            .ToDictionary(
                t => t.Id,
                t => new
                {
                    Abbrev = string.IsNullOrWhiteSpace(t.Abbrev) ? $"Team {t.Id}" : t.Abbrev!,
                    Owners = (t.Owners ?? Array.Empty<string>())
                        .Where(o => !string.IsNullOrWhiteSpace(o))
                        .ToArray(),
                }
            );

        var url =
            $"https://lm-api-reads.fantasy.espn.com/apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}?view=mRoster";
        using var res = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        res.EnsureSuccessStatusCode();

        await using var stream = await res.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var root = doc.RootElement;

        // teams is an array
        if (
            !root.TryGetProperty("teams", out var teamsNode)
            || teamsNode.ValueKind != JsonValueKind.Array
        )
        {
            return Array.Empty<EspnTeamRoster>();
        }

        var output = new List<EspnTeamRoster>(teamsNode.GetArrayLength());

        foreach (var teamNode in teamsNode.EnumerateArray())
        {
            var teamId = teamNode.TryGetProperty("id", out var idNode) ? idNode.GetInt32() : 0;
            var rosterEntries =
                teamNode.TryGetProperty("roster", out var rosterNode)
                && rosterNode.TryGetProperty("entries", out var entriesNode)
                    ? entriesNode.EnumerateArray()
                    : default;

            // look up team abbrev + first owner name from the website metadata
            string teamName = $"Team {teamId}";
            string ownerName = "";
            if (teamMeta.TryGetValue(teamId, out var meta))
            {
                teamName = meta.Abbrev;
                if (
                    meta.Owners.Length > 0
                    && espnMemberBySwid.TryGetValue(meta.Owners[0], out var disp)
                )
                {
                    ownerName = $"{disp?.FirstName} {disp?.LastName}" ?? disp?.DisplayName ?? "";
                }
            }

            var team = new EspnTeamRoster
            {
                TeamId = teamId.ToString(),
                TeamName = !string.IsNullOrWhiteSpace(teamName) ? teamName : $"Team {teamId}",
                Owner = ownerName,
            };

            if (
                teamNode.TryGetProperty("roster", out var rosterEl)
                && rosterEl.TryGetProperty("entries", out var entriesEl)
                && entriesEl.ValueKind == JsonValueKind.Array
            )
            {
                foreach (var entryEl in entriesEl.EnumerateArray())
                {
                    if (!entryEl.TryGetProperty("playerPoolEntry", out var ppeEl))
                    {
                        continue;
                    }

                    if (!ppeEl.TryGetProperty("player", out var playerEl))
                    {
                        continue;
                    }

                    var espnId = playerEl.TryGetProperty("id", out var id2)
                        ? id2.GetInt64().ToString()
                        : "";
                    var fullName = playerEl.TryGetProperty("fullName", out var fn)
                        ? fn.GetString() ?? ""
                        : "";
                    var posId = playerEl.TryGetProperty("defaultPositionId", out var pos)
                        ? pos.GetInt32()
                        : 0;
                    var teamIdNfl = playerEl.TryGetProperty("proTeamId", out var pt)
                        ? pt.GetInt32()
                        : -1;

                    if (string.IsNullOrWhiteSpace(espnId))
                    {
                        continue;
                    }

                    team.Players.Add(
                        new EspnRosterPlayer
                        {
                            EspnId = espnId,
                            FullName = fullName,
                            Position = MapEspnPosition(posId),
                            ProTeam = MapEspnProTeam(teamIdNfl),
                        }
                    );
                }
            }

            output.Add(team);
        }

        return output;
    }

    // Minimal mappings (extend as needed)
    private static string MapEspnPosition(int id) =>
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

    private static string MapEspnProTeam(int id) =>
        id switch
        {
            1 => "ATL",
            2 => "BUF",
            3 => "CHI",
            4 => "CIN",
            5 => "CLE",
            6 => "DAL",
            7 => "DEN",
            8 => "DET",
            9 => "GB",
            10 => "TEN", // (old HOU Oilers mapping in some old payloads)
            11 => "IND",
            12 => "KC",
            13 => "LV", // Raiders
            14 => "LAR",
            15 => "MIA",
            16 => "MIN",
            17 => "NE",
            18 => "NO",
            19 => "NYG",
            20 => "NYJ",
            21 => "PHI",
            22 => "ARI",
            23 => "PIT",
            24 => "LAC",
            25 => "SF",
            26 => "SEA",
            27 => "TB",
            28 => "WSH",
            29 => "CAR",
            30 => "JAX",
            33 => "BAL",
            34 => "HOU",
            35 => "CLE", // sometimes used for CLE in certain feeds
            _ => "FA",
        };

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
                if (
                    disk is not null
                    && (DateTimeOffset.UtcNow - disk.FetchedAtUtc) < TimeSpan.FromDays(7)
                )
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
            catch
            { /* ignore; fetch fresh */
            }
        }

        // 3) fetch fresh
        var url =
            $"https://lm-api-reads.fantasy.espn.com/apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}?view=mSettings&view=mTeam&view=mTeamOwners";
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
            var json = JsonSerializer.Serialize(
                cache,
                new JsonSerializerOptions { WriteIndented = true }
            );
            await File.WriteAllTextAsync(path, json, ct);
        }
        catch
        { /* non-fatal */
        }

        return site;
    }

    private static EspnLeagueWebsite ToWebsiteModel(EspnLeagueWebsiteCache c) =>
        new()
        {
            Id = int.TryParse(c.LeagueId, out var lid) ? lid : (int?)null,
            SeasonId = c.Season,
            Settings = new EspnSettings { Name = c.LeagueName },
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
            FetchedAtUtc = DateTimeOffset.UtcNow,
        };

        // SWID → DisplayName
        if (site.Members is { Length: > 0 })
        {
            foreach (var m in site.Members)
            {
                if (!string.IsNullOrWhiteSpace(m.Id) && !string.IsNullOrWhiteSpace(m.DisplayName))
                {
                    cache.SwidToEspnMember[m.Id!] = m!;
                }
            }
        }

        // TeamId → TeamMeta (abbrev + owners + owner names)
        if (site.Teams is { Length: > 0 })
        {
            foreach (var t in site.Teams)
            {
                var owners = (t.Owners ?? Array.Empty<string>())
                    .Where(o => !string.IsNullOrWhiteSpace(o))
                    .ToArray();

                var ownerNames = owners
                    .Select(swid =>
                        cache.SwidToEspnMember.TryGetValue(swid, out var espnMember)
                            ? !string.IsNullOrEmpty(espnMember?.LastName)
                                ? $"{espnMember?.FirstName} {espnMember?.LastName}"
                                : espnMember?.DisplayName
                            : swid
                    )
                    .ToArray();

                cache.TeamMeta[t.Id.ToString()] = new TeamMeta
                {
                    TeamAbbrev = t.Abbrev ?? $"Team {t.Id}",
                    Owners = owners,
                    OwnerNames = ownerNames,
                };
            }
        }

        return cache;
    }

    // What you write/read to disk
    public sealed class EspnLeagueWebsiteCache
    {
        public int Season { get; set; }
        public string LeagueId { get; set; } = "";
        public string LeagueName { get; set; } = "";
        public Dictionary<string, EspnMember> SwidToEspnMember { get; set; } = new();
        public Dictionary<string, TeamMeta> TeamMeta { get; set; } = new(); // "1".."N"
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
