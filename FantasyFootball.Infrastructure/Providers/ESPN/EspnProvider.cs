// FantasyFootball.Infrastructure/Providers/Espn/EspnProvider.cs
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.Espn;

public sealed class EspnProvider(
    IEspnClient client,
    IOptions<EspnOptions> options,
    IPlayerIdCrosswalk crosswalk, // ESPN -> internal (Sleeper is source of truth)
    IPlayerResolver resolver, // internal -> PlayerDto (from Sleeper snapshot)
    ILogger<EspnProvider> logger
) : IFantasyProvider
{
    private readonly EspnOptions _opts = options.Value;

    public async Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default)
    {
        EspnLeague? raw = null;
        try
        {
            raw = await client.GetLeagueAsync(_opts.Season, leagueId, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "ESPN GetLeagueAsync failed for {LeagueId}", leagueId);
        }

        return new LeagueDto(
            LeagueId: leagueId,
            Name: raw?.Name ?? $"ESPN {leagueId}",
            Season: _opts.Season,
            Platform: "espn",
            Sport: "nfl"
        );
    }

    public async Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default)
    {
        IReadOnlyList<EspnTeamRoster> teams = Array.Empty<EspnTeamRoster>();
        try
        {
            teams = await client.GetRostersAsync(_opts.Season, leagueId, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "ESPN GetRostersAsync failed for {LeagueId}", leagueId);
        }

        var mappedTeams = new List<TeamWithPlayersDto>(teams.Count);

        foreach (var t in teams)
        {
            // 1) ESPN ids -> internal ids via crosswalk
            var internalIds = crosswalk.MapEspnToInternal(t.PlayerIds);

            // 2) internal ids -> full PlayerDto via Sleeper snapshot
            var players = new List<PlayerDto>(internalIds.Count);
            foreach (var id in internalIds)
            {
                var pd = resolver.ResolveByInternalId(id);
                if (pd is not null)
                    players.Add(pd);
            }

            var teamDto = new TeamDto(
                TeamId: t.TeamId,
                Name: t.TeamName,
                Owner: t.Owner ?? string.Empty
            );

            mappedTeams.Add(new TeamWithPlayersDto(teamDto, players));
        }

        return new RosterDto(LeagueId: leagueId, Teams: mappedTeams);
    }

    public Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
        string leagueId,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<WaiverEntryDto>>(Array.Empty<WaiverEntryDto>());
}
