using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FantasyFootball.Application.Trending;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

public sealed class SleeperApiClient
{
    public SleeperApiClient(
        HttpClient http,
        ILogger<SleeperApiClient> logger,
        JsonSerializerOptions? json = null
    )
    {
        _http = http;
        _logger = logger;
        _jsonOptions = json ?? new JsonSerializerOptions(JsonSerializerDefaults.Web);
    }

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;
    private readonly ILogger<SleeperApiClient> _logger;
    private readonly JsonSerializerOptions _jsonOptions;

    // --- League, Users, Rosters -------------------------------------------------

    internal async Task<SleeperLeague?> GetLeagueAsync(string leagueId, CancellationToken ct)
    {
        try
        {
            var resp = await _http.GetAsync($"v1/league/{leagueId}", ct);
            if (resp.StatusCode == HttpStatusCode.NotFound)
            {
                _logger.LogInformation("Sleeper league {LeagueId} not found (404).", leagueId);
                return null;
            }
            resp.EnsureSuccessStatusCode();
            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            return await JsonSerializer.DeserializeAsync<SleeperLeague>(stream, _jsonOptions, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new HttpRequestException($"Error fetching Sleeper league {leagueId}.", ex);
        }
    }

    internal async Task<List<SleeperUser>> GetUsersAsync(string leagueId, CancellationToken ct)
    {
        var response = await _http.GetAsync($"v1/league/{leagueId}/users", ct);

        response.EnsureSuccessStatusCode();

        var content = await response.Content.ReadAsStringAsync(ct);

        var sleeperUsers = JsonSerializer.Deserialize<List<SleeperUser>>(content, _jsonOptions)
            ?? new List<SleeperUser>();

        return sleeperUsers;
    }

    internal async Task<List<SleeperRoster>?> GetRostersAsync(string leagueId, CancellationToken ct)
    {
        try
        {
            var resp = await _http.GetAsync($"v1/league/{leagueId}/rosters", ct);
            if (resp.StatusCode == HttpStatusCode.NotFound)
            {
                _logger.LogInformation(
                    "Sleeper rosters for league {LeagueId} not found (404).",
                    leagueId
                );
                return null;
            }
            resp.EnsureSuccessStatusCode();
            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            var rosters = await JsonSerializer.DeserializeAsync<List<SleeperRoster>>(
                stream,
                _jsonOptions,
                ct
            );
            return rosters;
        }
        catch (HttpRequestException ex)
        {
            throw new HttpRequestException(
                $"Error fetching Sleeper rosters for league {leagueId}.",
                ex
            );
        }
    }

    /// <summary>A week's roster pairings (<c>GET /v1/league/{id}/matchups/{week}</c>); null on 404.</summary>
    internal async Task<List<SleeperMatchupEntry>?> GetMatchupsAsync(
        string leagueId,
        int week,
        CancellationToken ct
    )
    {
        try
        {
            var resp = await _http.GetAsync($"v1/league/{leagueId}/matchups/{week}", ct);
            if (resp.StatusCode == HttpStatusCode.NotFound)
            {
                _logger.LogInformation(
                    "Sleeper matchups not found (404) for league {LeagueId}, week {Week}.",
                    leagueId,
                    week
                );
                return null;
            }
            resp.EnsureSuccessStatusCode();
            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            return await JsonSerializer.DeserializeAsync<List<SleeperMatchupEntry>>(
                stream,
                _jsonOptions,
                ct
            );
        }
        catch (HttpRequestException ex)
        {
            throw new HttpRequestException(
                $"Error fetching Sleeper matchups for league {leagueId}, week {week}.",
                ex
            );
        }
    }

    /// <summary>The playoff bracket (<c>GET /v1/league/{id}/winners_bracket</c>); null on 404.</summary>
    internal async Task<List<SleeperBracketGame>?> GetWinnersBracketAsync(
        string leagueId,
        CancellationToken ct
    )
    {
        var resp = await _http.GetAsync($"v1/league/{leagueId}/winners_bracket", ct);
        if (resp.StatusCode == HttpStatusCode.NotFound)
            return null;
        resp.EnsureSuccessStatusCode();
        await using var stream = await resp.Content.ReadAsStreamAsync(ct);
        return await JsonSerializer.DeserializeAsync<List<SleeperBracketGame>>(
            stream,
            _jsonOptions,
            ct
        );
    }

    /// <summary>
    /// The numeric <c>user_id</c> for a username (<c>GET /v1/user/{handle}</c>); null when Sleeper
    /// has no such user (404, or a 200 with a null body) or returns no user_id.
    /// </summary>
    internal async Task<string?> GetUserIdAsync(string handle, CancellationToken ct)
    {
        var resp = await _http.GetAsync($"v1/user/{Uri.EscapeDataString(handle)}", ct);
        if (resp.StatusCode == HttpStatusCode.NotFound)
            return null;

        resp.EnsureSuccessStatusCode();
        await using var stream = await resp.Content.ReadAsStreamAsync(ct);
        var user = await JsonSerializer.DeserializeAsync<SleeperUserLookup>(
            stream,
            _jsonOptions,
            ct
        );
        return string.IsNullOrWhiteSpace(user?.user_id) ? null : user.user_id;
    }

    /// <summary>
    /// Leagues a user belongs to for a season; null when Sleeper gives no list (404, or a 200 with
    /// a null body), which is not the same as the empty list of a user with no leagues.
    /// </summary>
    internal async Task<List<SleeperLeague>?> GetUserLeaguesAsync(
        string userId,
        int season,
        CancellationToken ct
    )
    {
        var resp = await _http.GetAsync($"v1/user/{userId}/leagues/nfl/{season}", ct);
        if (resp.StatusCode == HttpStatusCode.NotFound)
            return null;
        resp.EnsureSuccessStatusCode();
        await using var stream = await resp.Content.ReadAsStreamAsync(ct);
        return await JsonSerializer.DeserializeAsync<List<SleeperLeague>>(stream, _jsonOptions, ct);
    }

    internal async Task<SleeperState?> GetNflStateAsync(CancellationToken ct) =>
        await _http.GetFromJsonAsync<SleeperState>("v1/state/nfl", JsonOpts, ct);

    /// <summary>The season's regular-season games (undocumented <c>GET /schedule/nfl/regular/{season}</c>).</summary>
    internal async Task<IReadOnlyList<SleeperScheduleGame>> GetScheduleAsync(
        string season,
        CancellationToken ct
    ) =>
        await _http.GetFromJsonAsync<List<SleeperScheduleGame>>(
            $"schedule/nfl/regular/{Uri.EscapeDataString(season)}",
            _jsonOptions,
            ct
        ) ?? [];

    internal async Task<IReadOnlyList<SleeperTransaction>?> GetTransactionsAsync(
        string leagueId,
        int? week,
        CancellationToken ct
    )
    {
        var path = week.HasValue
            ? $"v1/league/{leagueId}/transactions/{week.Value}"
            : $"v1/league/{leagueId}/transactions";
        try
        {
            var resp = await _http.GetAsync(path, ct);
            if (resp.StatusCode == HttpStatusCode.NotFound)
            {
                _logger.LogInformation(
                    "Sleeper transactions not found (404) for league {LeagueId}, week {Week}.",
                    leagueId,
                    week
                );
                return null;
            }
            resp.EnsureSuccessStatusCode();
            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            var data = await JsonSerializer.DeserializeAsync<IReadOnlyList<SleeperTransaction>>(
                stream,
                _jsonOptions,
                ct
            );
            return data;
        }
        catch (HttpRequestException ex)
        {
            throw new HttpRequestException(
                $"Error fetching Sleeper transactions for league {leagueId}, week {week}.",
                ex
            );
        }
    }

    internal async Task<IReadOnlyList<TrendingSignalEntry>> GetTrendingAsync(
        string activityType,
        int lookbackHours,
        int limit,
        CancellationToken ct = default
    )
    {
        var response = await _http.GetAsync(
            $"v1/players/nfl/trending/{activityType}?lookback_hours={lookbackHours}&limit={limit}",
            ct
        );
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var entries = await JsonSerializer.DeserializeAsync<List<SleeperTrendingEntry>>(
            stream,
            _jsonOptions,
            ct
        );

        return entries
            ?.Select(entry => new TrendingSignalEntry(entry.PlayerId, entry.Count))
            .ToList()
            ?? [];
    }

    // --- Players (big payload; use ETag + conditional GET) ----------------------

    /// <summary>
    /// Fetches the NFL players catalog. If you pass a previous ETag, a 304 will return (null, sameEtag).
    /// </summary>
    internal async Task<(
        Dictionary<string, SleeperPlayer>? players,
        string? etag
    )> GetPlayersNflAsync(string? previousEtag, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "v1/players/nfl");
        if (!string.IsNullOrWhiteSpace(previousEtag))
        {
            req.Headers.IfNoneMatch.ParseAdd(previousEtag);
        }

        using var res = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);

        // Not Modified – keep existing cache
        if (res.StatusCode == System.Net.HttpStatusCode.NotModified)
        {
            var notModTag = res.Headers.ETag?.Tag;
            return (null, notModTag ?? previousEtag);
        }

        res.EnsureSuccessStatusCode();

        await using var stream = await res.Content.ReadAsStreamAsync(ct);
        var dict = await JsonSerializer.DeserializeAsync<Dictionary<string, SleeperPlayer>>(
            stream,
            JsonOpts,
            ct
        );

        return (dict ?? new Dictionary<string, SleeperPlayer>(), res.Headers.ETag?.Tag);
    }
}
