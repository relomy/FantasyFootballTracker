// FantasyFootball.Infrastructure/Providers/Espn/EspnProvider.cs
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.Espn;

public sealed class EspnProvider(
    IEspnClient client,
    IOptions<EspnOptions> options,
    IPlayerIdCrosswalk crosswalk, // ESPN -> internal (Sleeper is source of truth)
    IPlayerResolver resolver, // internal -> PlayerDto (from Sleeper snapshot)
    IPlayersCatalog catalog, // for fuzzy name search fallback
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
            var players = new List<PlayerDto>(t.Players.Count);

            foreach (var p in t.Players)
            {
                // 1) Crosswalk: ESPN id -> internal id
                var internalId = crosswalk.MapEspnToInternal(p.EspnId);

                // 2) Fallback: name-based search when crosswalk misses
                if (internalId is null && !string.IsNullOrWhiteSpace(p.FullName))
                {
                    try
                    {
                        // Ask for a few candidates; ranker already normalizes
                        var candidates = await catalog.SearchByNameAsync(p.FullName, limit: 5, ct);

                        // Heuristics: prefer same position, then matching NFL team
                        var best = candidates
                            .OrderByDescending(c =>
                                (
                                    string.Equals(
                                        c.Position,
                                        p.Position,
                                        StringComparison.OrdinalIgnoreCase
                                    )
                                        ? 2
                                        : 0
                                )
                                + (
                                    string.Equals(
                                        c.NflTeam,
                                        p.ProTeam,
                                        StringComparison.OrdinalIgnoreCase
                                    )
                                        ? 1
                                        : 0
                                )
                            )
                            .ThenBy(c => c.FullName, StringComparer.OrdinalIgnoreCase)
                            .FirstOrDefault();

                        if (best is not null)
                        {
                            internalId = best.PlayerId;
                            logger.LogInformation(
                                "Fallback matched ESPN({EspnId}) '{Name}' -> internal '{InternalId}' [{Pos}/{Team}]",
                                p.EspnId,
                                p.FullName,
                                internalId,
                                p.Position,
                                p.ProTeam
                            );
                            // Optional: persist learned mapping here if/when you add an augment store
                            // crosswalk.AddLearnedMapping(p.EspnId, internalId);
                        }
                        else
                        {
                            logger.LogInformation(
                                "No match for ESPN({EspnId}) '{Name}' [{Pos}/{Team}]",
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
                            "Fallback search failed for '{Name}' (ESPN id {EspnId})",
                            p.FullName,
                            p.EspnId
                        );
                    }
                }

                // 3) Resolve internal id -> PlayerDto
                if (internalId is not null)
                {
                    var dto = resolver.ResolveByInternalId(internalId);
                    if (dto is not null)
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
