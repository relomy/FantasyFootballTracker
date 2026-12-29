using System.Net.Http.Json;
using System.Text.Json;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// The league's playoffs from one read (mMatchupScore, mSettings, mTeam, mStandings). Null before
/// they start and for a league without playoffs. Throws on a non-2xx response or a payload that
/// lacks what the bracket needs (docs/adr/0004).
/// </summary>
public interface IEspnPlayoffReader
{
    Task<EspnPlayoffSeason?> ReadAsync(int season, string leagueId, CancellationToken ct);
}

public sealed class EspnPlayoffReader(IHttpClientFactory httpFactory) : IEspnPlayoffReader
{
    private readonly HttpClient _http = httpFactory.CreateClient("espn");

    public async Task<EspnPlayoffSeason?> ReadAsync(
        int season,
        string leagueId,
        CancellationToken ct
    )
    {
        var url =
            $"apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}?view=mMatchupScore&view=mSettings&view=mTeam&view=mStandings";
        using var res = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        res.EnsureSuccessStatusCode();

        var payload = await res.Content.ReadFromJsonAsync<EspnPlayoffPayload>(ct);
        return EspnPlayoffSeason.From(
            payload ?? throw new JsonException("Empty ESPN playoff payload.")
        );
    }
}
