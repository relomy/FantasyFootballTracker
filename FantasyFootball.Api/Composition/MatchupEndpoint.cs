using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.Validation;
using Microsoft.AspNetCore.Mvc;

namespace FantasyFootball.Api.Composition;

public static class MatchupEndpoint
{
    /// <summary>
    /// Maps GET /api/leagues/{provider}/{leagueId}/matchup?teamId=: the team's opponent for the
    /// current matchup week. The team is named by the caller because "Viewing as" is the client's
    /// choice, not the server's owned-by-me identity. No pairing answers 200 with no opponent; a
    /// provider failure propagates, so the route answers 502 (docs/adr/0004).
    /// </summary>
    public static WebApplication MapMatchupEndpoint(this WebApplication app)
    {
        app.MapGet(
                "/api/leagues/{provider}/{leagueId}/matchup",
                async Task<IResult> (
                    string provider,
                    string leagueId,
                    [FromQuery] string? teamId,
                    [FromServices] IProviderResolver providerResolver,
                    [FromServices] ILeagueValidator validator,
                    [FromServices] IProviderValidator providerValidator,
                    [FromServices] TimeProvider clock,
                    [FromServices] ILogger<Program> log,
                    CancellationToken ct
                ) =>
                {
                    validator.ValidateLeagueId(leagueId);
                    providerValidator.ValidateProvider(provider);
                    if (string.IsNullOrWhiteSpace(teamId))
                        throw new ValidationException("teamId is required.");

                    var fantasyProvider = providerResolver.Resolve(provider);
                    var matchup = await fantasyProvider.GetMatchupAsync(
                        leagueId,
                        teamId.Trim(),
                        ct
                    );
                    matchup = await RosterDefenseRanks.AttachAsync(
                        matchup,
                        fantasyProvider,
                        leagueId,
                        clock,
                        log,
                        ct
                    );
                    log.LogInformation(
                        "Matchup retrieved for league {LeagueId} team {TeamId} (week {Week}, paired: {Paired})",
                        leagueId,
                        teamId,
                        matchup.Week,
                        matchup.Opponent is not null
                    );

                    return Results.Ok(matchup);
                }
            )
            .WithName("GetMatchup")
            .WithSummary("Get a team's opponent for the current matchup week")
            .Produces<MatchupDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status502BadGateway);

        return app;
    }
}
