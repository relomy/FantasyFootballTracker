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
    /// The league's schedule and current matchup period (mMatchup). Throws on a non-2xx response or
    /// a payload without a schedule array.
    /// </summary>
    Task<EspnSchedule> GetScheduleAsync(int season, string leagueId, CancellationToken ct);

    /// <summary>
    /// Every free agent and player on waivers in the league (kona_player_info filtered by status),
    /// read a page at a time. Throws on a non-2xx response or a malformed payload.
    /// </summary>
    Task<IReadOnlyList<EspnPoolPlayer>> GetFreeAgentsAndWaiversAsync(
        int season,
        string leagueId,
        CancellationToken ct
    );
}
