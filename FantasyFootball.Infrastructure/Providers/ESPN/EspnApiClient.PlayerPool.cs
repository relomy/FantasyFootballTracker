using System.Text.Json;

namespace FantasyFootball.Infrastructure.Providers.Espn;

public sealed partial class EspnApiClient
{
    public async Task<IReadOnlyList<EspnPoolPlayer>> GetPlayerPoolAsync(
        int season,
        string leagueId,
        IReadOnlyCollection<long> espnPlayerIds,
        CancellationToken ct
    )
    {
        var url =
            $"https://lm-api-reads.fantasy.espn.com/apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}?view=kona_player_info";
        // filterIds returns exactly the requested players, rostered or not (wiki evidence).
        var filter = JsonSerializer.Serialize(
            new { players = new { filterIds = new { value = espnPlayerIds } } }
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
