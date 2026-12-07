using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Validation;
using Microsoft.AspNetCore.Mvc;

namespace FantasyFootball.Api.Composition;

public static class ActivityEndpoint
{
    /// <summary>
    /// Maps GET /api/leagues/{provider}/{leagueId}/activity?weeks=2: the league's Recent activity,
    /// newest first. A provider failure propagates, so the route answers 502 (docs/adr/0004).
    /// </summary>
    public static WebApplication MapActivityEndpoint(this WebApplication app)
    {
        app.MapGet(
                "/api/leagues/{provider}/{leagueId}/activity",
                async Task<IResult> (
                    string provider,
                    string leagueId,
                    [FromQuery] string? weeks,
                    [FromServices] IProviderResolver providerResolver,
                    [FromServices] ILeagueValidator validator,
                    [FromServices] IProviderValidator providerValidator,
                    [FromServices] ILogger<Program> log,
                    CancellationToken ct
                ) =>
                {
                    validator.ValidateLeagueId(leagueId);
                    providerValidator.ValidateProvider(provider);
                    var validatedWeeks = ActivityWeeksValidator.Validate(weeks);

                    var feed = await providerResolver
                        .Resolve(provider)
                        .GetActivityAsync(leagueId, validatedWeeks, ct);
                    log.LogInformation(
                        "Activity retrieved for league {LeagueId} ({Weeks} weeks) with {Count} entries",
                        leagueId,
                        validatedWeeks,
                        feed.Count
                    );

                    return Results.Ok(feed);
                }
            )
            .WithName("GetActivity")
            .WithSummary("Get the league's recent activity, newest first")
            .Produces<IReadOnlyList<ActivityEntryDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status502BadGateway);

        return app;
    }
}
