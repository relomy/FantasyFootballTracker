using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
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
    private JsonSerializerOptions _jsonOptions;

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
            _logger.LogError(ex, "Error fetching Sleeper league {LeagueId}", leagueId);
            throw;
        }
    }

    internal async Task<List<SleeperUser>> GetUsersAsync(string leagueId, CancellationToken ct) =>
        await _http.GetFromJsonAsync<List<SleeperUser>>($"v1/league/{leagueId}/users", JsonOpts, ct)
        ?? [];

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
            _logger.LogError(ex, "Error fetching Sleeper rosters for league {LeagueId}", leagueId);
            throw;
        }
    }

    internal async Task<SleeperState?> GetNflStateAsync(CancellationToken ct) =>
        await _http.GetFromJsonAsync<SleeperState>("v1/state/nfl", JsonOpts, ct);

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
            _logger.LogError(
                ex,
                "Error fetching Sleeper transactions for league {LeagueId}, week {Week}",
                leagueId,
                week
            );
            throw;
        }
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

// --- Response shapes (minimal) --------------------------------------------------

internal sealed record SleeperLeague(string league_id, string name, int season, string sport);

internal sealed record SleeperUser(string user_id, string display_name);

internal sealed record SleeperRoster(int roster_id, string? owner_id, List<string>? players);

internal sealed record SleeperState(string season_type, int? week);

public sealed record SleeperTransaction(
    string status,
    string type,
    SleeperTransactionSettings? settings,
    int leg,
    Dictionary<string, int>? adds,
    Dictionary<string, int>? drops,
    List<int>? roster_ids,
    string? transaction_id = null,
    long? created = null
);

public sealed record SleeperTransactionSettings(
    [property: JsonPropertyName("waiver_bid")] int? WaiverBid,
    int? seq = null
);

internal sealed record SleeperPlayer(
    string? first_name,
    string? last_name,
    string? full_name,
    string? position,
    string? team, // NFL team code like "SF"
    [property: JsonConverter(typeof(FlexibleStringConverter))] string? espn_id
);
