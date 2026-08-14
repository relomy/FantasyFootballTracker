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
}
