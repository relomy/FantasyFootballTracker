using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.Services;
using FantasyFootball.Application.Trending;
using FantasyFootball.Application.Validation;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Api.Composition;

/// <summary>Maps the configured leagues, a league, its roster and its waivers: GET /api/leagues and /api/leagues/{provider}/{leagueId}[/roster|/waivers].</summary>
public static class LeaguesEndpoint
{
    public static WebApplication MapLeaguesEndpoint(this WebApplication app)
    {
        app.MapGet(
                "/api/leagues",
                async Task<IResult> (
                    [FromServices] IOptions<LeaguesOptions> leaguesOptions,
                    [FromServices] IProviderResolver providerResolver,
                    [FromServices] ILogger<Program> log,
                    CancellationToken ct
                ) =>
                {
                    var result = new List<ConfiguredLeagueDto>();

                    foreach (var league in leaguesOptions.Value.GetAll())
                    {
                        // Enrich each configured league via the provider's GetLeague. One bad
                        // provider/league must not blank the whole response: on any failure the
                        // league stays listed, degraded (name = configured default, season = null).
                        var name = league.LeagueName;
                        int? season = null;

                        try
                        {
                            var details = await providerResolver
                                .Resolve(league.Provider)
                                .GetLeagueAsync(league.LeagueId, ct);

                            if (details is not null)
                            {
                                name = details.Name;
                                season = details.Season;
                            }
                        }
                        catch (ProviderNotEnabledException)
                        {
                            // A disabled provider is skipped entirely, like the ownership readers do.
                            continue;
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException)
                        {
                            log.LogWarning(
                                ex,
                                "Could not enrich league {Provider}/{LeagueId}; listing degraded.",
                                league.Provider,
                                league.LeagueId
                            );
                        }

                        result.Add(
                            new ConfiguredLeagueDto(league.Provider, league.LeagueId, name, season)
                        );
                    }

                    return Results.Ok(result);
                }
            )
            .WithName("GetLeagues")
            .WithSummary("List configured leagues, enriched with display name and season")
            .Produces<IReadOnlyList<ConfiguredLeagueDto>>(StatusCodes.Status200OK);

        app.MapGet(
                "/api/leagues/{provider}/{leagueId}",
                async Task<IResult> (
                    string provider,
                    string leagueId,
                    [FromServices] IProviderResolver providerResolver,
                    [FromServices] ILeagueValidator validator,
                    [FromServices] IProviderValidator providerValidator,
                    [FromServices] ILogger<Program> log,
                    CancellationToken ct
                ) =>
                {
                    validator.ValidateLeagueId(leagueId);
                    providerValidator.ValidateProvider(provider);

                    var fantasyProvider = providerResolver.Resolve(provider);

                    var league = await fantasyProvider.GetLeagueAsync(leagueId, ct);

                    if (league is null)
                    {
                        return EndpointProblems.NotFound(
                            "League not found",
                            "ResourceNotFoundException"
                        );
                    }

                    log.LogInformation(
                        "League retrieved: {LeagueId} - {LeagueName}",
                        leagueId,
                        league?.Name ?? "(not found)"
                    );

                    return Results.Ok(league);
                }
            )
            .WithName("GetLeague")
            .WithSummary("Get league details")
            .Produces<LeagueDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(
                "/api/leagues/{provider}/{leagueId}/roster",
                async Task<IResult> (
                    string provider,
                    string leagueId,
                    [FromServices] IProviderResolver providerResolver,
                    [FromServices] ILeagueValidator validator,
                    [FromServices] IProviderValidator providerValidator,
                    [FromServices] OwnedByMeMatcher matcher,
                    [FromServices] IPlayersCatalog catalog,
                    [FromServices] IByeWeekSource byeWeeks,
                    [FromServices] TimeProvider clock,
                    ILogger<Program> log,
                    CancellationToken ct
                ) =>
                {
                    validator.ValidateLeagueId(leagueId);
                    providerValidator.ValidateProvider(provider);

                    var fantasyProvider = providerResolver.Resolve(provider);
                    var me = await matcher.ForAsync(provider, ct);
                    var roster = me.WithOwnedByMe(
                        await fantasyProvider.GetRostersAsync(leagueId, ct)
                    );
                    roster = await RosterInjuries.AttachAsync(roster, catalog, log, ct);
                    roster = await RosterByeWeeks.AttachAsync(roster, byeWeeks, ct);
                    roster = await RosterDefenseRanks.AttachAsync(
                        roster,
                        fantasyProvider,
                        clock,
                        log,
                        ct
                    );

                    if (roster.Teams.Count == 0)
                        log.LogWarning("League {LeagueId} has no teams/rosters.", leagueId);

                    log.LogInformation(
                        "Roster retrieved for league {LeagueId} with {TeamCount} teams",
                        roster.LeagueId,
                        roster.Teams.Count
                    );

                    return Results.Ok(roster);
                }
            )
            .WithName("GetRosters")
            .WithSummary("Get league rosters")
            .Produces<RosterDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(
                "/api/leagues/{provider}/{leagueId}/waivers",
                async Task<IResult> (
                    string provider,
                    string leagueId,
                    [FromQuery] string? week,
                    [FromServices] IProviderResolver providerResolver,
                    [FromServices] ILeagueValidator validator,
                    [FromServices] IProviderValidator providerValidator,
                    [FromServices] IWeekValidator weekValidator,
                    [FromServices] ILogger<Program> log,
                    CancellationToken ct
                ) =>
                {
                    validator.ValidateLeagueId(leagueId);
                    providerValidator.ValidateProvider(provider);
                    var validatedWeek = weekValidator.ValidateWeek(week);

                    var fantasyProvider = providerResolver.Resolve(provider);

                    var waivers = await fantasyProvider.GetWaiversAsync(
                        leagueId,
                        validatedWeek,
                        ct
                    );
                    log.LogInformation(
                        "Waivers retrieved for league {LeagueId} (week {Week}) with {Count} entries",
                        leagueId,
                        validatedWeek,
                        waivers.Count
                    );

                    return Results.Ok(waivers);
                }
            )
            .WithName("GetWaivers")
            .WithSummary("Get waiver results for the (optional) week")
            .Produces<IReadOnlyList<WaiverEntryDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
