using System.Text.Json;

namespace FantasyFootball.Infrastructure.Providers.Espn;

public sealed partial class EspnApiClient
{
    // A live league answered all 885 free agents and waivers in one 1000-entry page (wiki:
    // issue172-pr2-option-c-probe); the page cap only bounds a runaway.
    private const int MaxPoolPages = 10;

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
            $"https://lm-api-reads.fantasy.espn.com/apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}?view=kona_player_info";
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
