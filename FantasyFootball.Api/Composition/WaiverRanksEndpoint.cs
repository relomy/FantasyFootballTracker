using FantasyFootball.Application.WaiverRanks;
using FantasyFootball.Infrastructure.Providers.FantasyPros;
using Microsoft.AspNetCore.Mvc;

namespace FantasyFootball.Api.Composition;

public static class WaiverRanksEndpoint
{
    /// <summary>
    /// Registers the Waiver ranks module and its "fantasypros" HTTP client. The client has no
    /// retry policy: every request spends the daily quota.
    /// </summary>
    public static IServiceCollection AddWaiverRanks(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.Configure<FantasyProsOptions>(configuration.GetSection("FantasyPros"));
        services
            .AddHttpClient(FantasyProsRankings.ClientName)
            .ConfigureHttpClient(http => http.Timeout = TimeSpan.FromSeconds(10));
        services.AddSingleton<FantasyProsRankings>(); // holds the 6 hour cache
        services.AddTransient<IWaiverRanks, FantasyProsWaiverRanks>();
        return services;
    }

    /// <summary>Maps GET /api/waiver-ranks; a ranking that cannot be read answers 502.</summary>
    public static WebApplication MapWaiverRanksEndpoint(this WebApplication app)
    {
        app.MapGet(
                "/api/waiver-ranks",
                async Task<IResult> (
                    [FromServices] IWaiverRanks waiverRanks,
                    CancellationToken ct
                ) => Results.Ok(await waiverRanks.GetAsync(ct))
            )
            .WithName("GetWaiverRanks")
            .WithSummary("Get this week's waiver ranks with each league's availability")
            .Produces<WaiverRanksDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status502BadGateway);

        return app;
    }
}
