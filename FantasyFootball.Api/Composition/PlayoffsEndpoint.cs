using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Validation;
using Microsoft.AspNetCore.Mvc;

namespace FantasyFootball.Api.Composition;

public static class PlayoffsEndpoint
{
    /// <summary>
    /// Maps GET /api/leagues/{provider}/{leagueId}/playoffs. No bracket answers 200; a provider
    /// failure propagates, so the route answers 502 (docs/adr/0004).
    /// </summary>
    public static WebApplication MapPlayoffsEndpoint(this WebApplication app)
    {
        app.MapGet(
                "/api/leagues/{provider}/{leagueId}/playoffs",
                async Task<IResult> (
                    string provider,
                    string leagueId,
                    [FromServices] IProviderResolver providerResolver,
                    [FromServices] ILeagueValidator validator,
                    [FromServices] IProviderValidator providerValidator,
                    CancellationToken ct
                ) =>
                {
                    validator.ValidateLeagueId(leagueId);
                    providerValidator.ValidateProvider(provider);

                    var playoffs = await providerResolver
                        .Resolve(provider)
                        .GetPlayoffsAsync(leagueId, ct);
                    return Results.Ok(playoffs);
                }
            )
            .WithName("GetPlayoffs")
            .WithSummary("Get a league's playoff bracket and placement games")
            .Produces<PlayoffsDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status502BadGateway);

        return app;
    }
}
