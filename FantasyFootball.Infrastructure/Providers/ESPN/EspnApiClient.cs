using System.Net.Http.Json;
using System.Text.Json;

namespace FantasyFootball.Infrastructure.Providers.Espn;

public sealed class EspnApiClient : IEspnClient
{
    // A live league answered all 885 free agents and waivers in one 1000-entry page (wiki:
    // issue172-pr2-option-c-probe); the page cap only bounds a runaway.
    private const int MaxPoolPages = 10;

    private readonly HttpClient _http;
    private readonly JsonSerializerOptions? _jsonOptions;

    public EspnApiClient(IHttpClientFactory httpFactory, JsonSerializerOptions? json = null)
    {
        _http = httpFactory.CreateClient("espn");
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
        EspnLeagueView league,
        CancellationToken ct
    )
    {
        var url =
            $"apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}?view=mRoster&view=mTeam";
        using var res = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        res.EnsureSuccessStatusCode();

        await using var stream = await res.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return EspnRosterParser.Parse(doc.RootElement, leagueId, league);
    }

    /// <summary>The raw mSettings, mTeam and mTeamOwners read; <see cref="EspnLeagueMetadata"/> keeps it.</summary>
    public async Task<EspnLeagueWebsite?> GetLeagueWebsiteAsync(
        int season,
        string leagueId,
        CancellationToken ct
    )
    {
        var url =
            $"apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}?view=mSettings&view=mTeam&view=mTeamOwners";
        using var res = await _http.GetAsync(url, ct);
        res.EnsureSuccessStatusCode();

        return await res.Content.ReadFromJsonAsync<EspnLeagueWebsite>(cancellationToken: ct)
            ?? new EspnLeagueWebsite();
    }

    /// <summary>Entries per kona_player_info page. Settable so tests can page a small pool.</summary>
    internal int PoolPageSize { get; init; } = 1000;

    public async Task<IReadOnlyList<EspnPoolPlayer>> GetFreeAgentsAndWaiversAsync(
        int season,
        string leagueId,
        CancellationToken ct
    )
    {
        var players = new List<EspnPoolPlayer>();
        for (var page = 0; page < MaxPoolPages; page++)
        {
            var entries = await ReadPoolPageAsync(season, leagueId, page * PoolPageSize, ct);
            players.AddRange(entries);
            if (entries.Count < PoolPageSize)
                // A player whose rank moved between pages can appear twice.
                return players.DistinctBy(p => p.Id).ToList();
        }
        throw new InvalidOperationException(
            $"ESPN league {leagueId} has more than {MaxPoolPages} pages of free agents and waivers."
        );
    }

    private async Task<List<EspnPoolPlayer>> ReadPoolPageAsync(
        int season,
        string leagueId,
        int offset,
        CancellationToken ct
    )
    {
        var url =
            $"apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}?view=kona_player_info";
        // Sorted, so offset paging walks one stable order.
        var filter = JsonSerializer.Serialize(
            new
            {
                players = new
                {
                    filterStatus = new { value = new[] { "FREEAGENT", "WAIVERS" } },
                    limit = PoolPageSize,
                    offset,
                    sortPercOwned = new { sortPriority = 1, sortAsc = false },
                },
            }
        );
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("X-Fantasy-Filter", filter);

        using var res = await _http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            ct
        );
        res.EnsureSuccessStatusCode();

        await using var stream = await res.Content.ReadAsStreamAsync(ct);
        var envelope = await JsonSerializer.DeserializeAsync<EspnPlayerPoolEnvelope>(
            stream,
            _jsonOptions,
            ct
        );
        return envelope?.Players
            ?? throw new JsonException(
                $"ESPN kona_player_info payload for league {leagueId} has no players array."
            );
    }
}
