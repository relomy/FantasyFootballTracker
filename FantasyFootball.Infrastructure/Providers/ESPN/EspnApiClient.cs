// FantasyFootball.Infrastructure/Providers/Espn/EspnClient.cs
using System.Net.Http.Json;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.Espn;

public sealed class EspnClient(
    IHttpClientFactory httpFactory,
    IOptions<EspnOptions> options,
    ILogger<EspnClient> logger
) : IEspnClient
{
    private readonly HttpClient _http = httpFactory.CreateClient("espn");
    private readonly EspnOptions _opts = options.Value;

    public async Task<EspnLeague> GetLeagueAsync(int season, string leagueId, CancellationToken ct)
    {
        // NOTE: Endpoint shape is subject to change; keep deserialization defensive.
        var url =
            $"https://fantasy.espn.com/apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}";
        var league =
            await _http.GetFromJsonAsync<EspnLeague>(url, ct)
            ?? new EspnLeague { Id = leagueId, Name = $"ESPN {leagueId}" };
        return league;
    }

    public async Task<IReadOnlyList<EspnTeamRoster>> GetRostersAsync(
        int season,
        string leagueId,
        CancellationToken ct
    )
    {
        // Often rosters are included in league payload; start with a dedicated call for clarity.
        var url =
            $"https://fantasy.espn.com/apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}?view=mRoster";
        var league = await _http.GetFromJsonAsync<EspnLeagueWithRosters>(url, ct);
        return league
                ?.Teams?.Select(t => new EspnTeamRoster
                {
                    TeamId = t.Id?.ToString() ?? "0",
                    TeamName =
                        t.Location is { Length: > 0 } || t.Nickname is { Length: > 0 }
                            ? $"{t.Location} {t.Nickname}".Trim()
                            : $"Team {t.Id}",
                    PlayerIds =
                        t.Roster?.Entries?.Select(e => e.PlayerId?.ToString() ?? string.Empty)
                            .Where(s => !string.IsNullOrEmpty(s))
                            .ToArray() ?? Array.Empty<string>(),
                })
                .ToArray() ?? Array.Empty<EspnTeamRoster>();
    }

    public Task<IReadOnlyList<EspnWaiver>> GetWaiversAsync(
        int season,
        string leagueId,
        CancellationToken ct
    )
    {
        // Placeholder: not all views expose waivers the same way; return empty until implemented.
        return Task.FromResult<IReadOnlyList<EspnWaiver>>(Array.Empty<EspnWaiver>());
    }
}
