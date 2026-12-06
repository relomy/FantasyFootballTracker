namespace FantasyFootball.Infrastructure.Providers.Espn;

public interface IEspnClient
{
    Task<EspnLeague> GetLeagueAsync(int season, string leagueId, CancellationToken ct);
    Task<IReadOnlyList<EspnTeamRoster>> GetRostersAsync(
        int season,
        string leagueId,
        CancellationToken ct
    );
    Task<List<EspnTransaction>> GetWaiversAsync(
        int season,
        string leagueId,
        int? scoringPeriodId,
        CancellationToken ct
    );
    Task<EspnLeagueWebsite?> GetLeagueWebsiteAsync(
        int season,
        string leagueId,
        CancellationToken ct
    );

    /// <summary>
    /// The league's player pool entries for exactly <paramref name="espnPlayerIds"/>, in one
    /// kona_player_info call. Throws on a non-2xx response or a malformed payload.
    /// </summary>
    Task<IReadOnlyList<EspnPoolPlayer>> GetPlayerPoolAsync(
        int season,
        string leagueId,
        IReadOnlyCollection<long> espnPlayerIds,
        CancellationToken ct
    );
}
