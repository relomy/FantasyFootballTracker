using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

public sealed class SleeperApiClient
{
    public SleeperApiClient(HttpClient http, ILogger<SleeperApiClient> log)
    {
        _http = http;
        _ = log; // discard for now
    }

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;

    // --- League, Users, Rosters -------------------------------------------------

    internal async Task<SleeperLeague?> GetLeagueAsync(string leagueId, CancellationToken ct) =>
        await _http.GetFromJsonAsync<SleeperLeague>($"v1/league/{leagueId}", JsonOpts, ct);

    internal async Task<List<SleeperUser>> GetUsersAsync(string leagueId, CancellationToken ct) =>
        await _http.GetFromJsonAsync<List<SleeperUser>>($"v1/league/{leagueId}/users", JsonOpts, ct)
        ?? [];

    internal async Task<List<SleeperRoster>> GetRostersAsync(
        string leagueId,
        CancellationToken ct
    ) =>
        await _http.GetFromJsonAsync<List<SleeperRoster>>(
            $"v1/league/{leagueId}/rosters",
            JsonOpts,
            ct
        ) ?? [];

    internal async Task<SleeperState?> GetNflStateAsync(CancellationToken ct) =>
        await _http.GetFromJsonAsync<SleeperState>("v1/state/nfl", JsonOpts, ct);

    internal async Task<List<SleeperTransaction>> GetTransactionsAsync(
        string leagueId,
        int week,
        CancellationToken ct
    ) =>
        await _http.GetFromJsonAsync<List<SleeperTransaction>>(
            $"v1/league/{leagueId}/transactions/{week}",
            JsonOpts,
            ct
        ) ?? [];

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

internal sealed record SleeperTransaction(
    string transaction_id,
    string type,
    string status,
    int? roster_id,
    int? waiver_bid,
    Dictionary<string, string>? adds
);

internal sealed record SleeperPlayer(
    string? first_name,
    string? last_name,
    string? full_name,
    string? position,
    string? team // NFL team code like "SF"
);
