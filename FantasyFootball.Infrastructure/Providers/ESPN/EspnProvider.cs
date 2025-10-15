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
            Season: raw?.SeasonId ?? _opts.Season,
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
            var seenInternalIds = new HashSet<string>(StringComparer.Ordinal);
            var players = new List<PlayerDto>(t.Players.Count);

            foreach (var p in t.Players)
            {
                // 1) try crosswalk: ESPN id -> internal id
                var internalId = crosswalk.MapEspnToInternal(p.EspnId);

                PlayerDto? dto = null;

                // 2) resolve: internal id -> PlayerDto
                if (internalId is not null)
                {
                    dto = resolver.ResolveByInternalId(internalId);

                    if (dto is not null)
                    {
                        logger.LogInformation(
                            "[CROSSWALK] mapped ESPN({EspnId}) '{Name}' -> internal '{InternalId}' "
                                + "[ESPN {EPos}/{ETeam}] => [Sleeper {SPos}/{STeam}]",
                            p.EspnId,
                            p.FullName,
                            dto.PlayerId,
                            p.Position,
                            p.ProTeam,
                            dto.Position,
                            dto.NflTeam
                        );

                        // Optional: highlight differences to help spot drift in your catalog/crosswalk
                        if (
                            !string.Equals(
                                p.Position,
                                dto.Position,
                                StringComparison.OrdinalIgnoreCase
                            )
                            || !string.Equals(
                                p.ProTeam,
                                dto.NflTeam,
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            logger.LogDebug(
                                "[CROSSWALK] metadata mismatch for ESPN({EspnId}) '{Name}': "
                                    + "ESPN {EPos}/{ETeam} vs Sleeper {SPos}/{STeam}",
                                p.EspnId,
                                p.FullName,
                                p.Position,
                                p.ProTeam,
                                dto.Position,
                                dto.NflTeam
                            );
                        }
                    }
                }
                else if (!string.IsNullOrWhiteSpace(p.FullName))
                {
                    // 3) fallback: resolver does name + (position, pro team) matching via ranker
                    try
                    {
                        dto = await resolver
                            .ResolveByNameAndMeta(p.FullName, p.Position, p.ProTeam, ct)
                            .ConfigureAwait(false);

                        if (dto is not null)
                        {
                            logger.LogInformation(
                                "fallback matched ESPN({EspnId}) '{Name}' -> internal '{InternalId}' [{Pos}/{Team}]",
                                p.EspnId,
                                p.FullName,
                                dto.PlayerId,
                                p.Position,
                                p.ProTeam
                            );
                        }
                        else
                        {
                            logger.LogInformation(
                                "no match for ESPN({EspnId}) '{Name}' [{Pos}/{Team}]",
                                p.EspnId,
                                p.FullName,
                                p.Position,
                                p.ProTeam
                            );
                        }
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(
                            ex,
                            "fallback resolver failed for '{Name}' (ESPN id {EspnId})",
                            p.FullName,
                            p.EspnId
                        );
                    }
                }

                // 4) add if found and not a duplicate within team
                if (dto is not null && seenInternalIds.Add(dto.PlayerId))
                {
                    players.Add(dto);
                }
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
