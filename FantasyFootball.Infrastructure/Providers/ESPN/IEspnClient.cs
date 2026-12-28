namespace FantasyFootball.Infrastructure.Providers.Espn;

public interface IEspnClient
{
    Task<EspnLeague> GetLeagueAsync(int season, string leagueId, CancellationToken ct);

    /// <summary>
    /// The league's team rosters, with teams and owners named from <paramref name="league"/>.
    /// Throws on a non-2xx response or a payload without a teams array (docs/adr/0004).
    /// </summary>
    Task<IReadOnlyList<EspnTeamRoster>> GetRostersAsync(
        int season,
        string leagueId,
        EspnLeagueView league,
        CancellationToken ct
    );
    Task<List<EspnTransaction>> GetWaiversAsync(
        int season,
        string leagueId,
        int? scoringPeriodId,
        CancellationToken ct
    );

    /// <summary>The raw website metadata, read fresh each call; <see cref="EspnLeagueMetadata"/> caches it.</summary>
    Task<EspnLeagueWebsite?> GetLeagueWebsiteAsync(
        int season,
        string leagueId,
        CancellationToken ct
    );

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
