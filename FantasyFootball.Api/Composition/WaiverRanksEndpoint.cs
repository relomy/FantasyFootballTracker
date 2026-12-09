using FantasyFootball.Application.WaiverRanks;
using FantasyFootball.Infrastructure.WaiverRanks;
using Microsoft.AspNetCore.Mvc;

namespace FantasyFootball.Api.Composition;

public static class WaiverRanksEndpoint
{
    /// <summary>Registers the Waiver ranks module and the feeds of its Expert panels.</summary>
    public static IServiceCollection AddWaiverRanks(
        this IServiceCollection services,
        IConfiguration configuration
    ) => services.AddWaiverRanksModule(configuration);

    /// <summary>
    /// Maps GET /api/waiver-ranks?panel=; a missing panel is FantasyPros, an unknown one a 400, and
    /// a missing ranking is a 200 naming its state.
    /// </summary>
    public static WebApplication MapWaiverRanksEndpoint(this WebApplication app)
    {
        app.MapGet(
                "/api/waiver-ranks",
                async Task<IResult> (
                    [FromServices] IWaiverRanks waiverRanks,
                    CancellationToken ct,
                    string? panel = null
                ) => Results.Ok(await waiverRanks.GetAsync(PanelOf(panel), ct))
            )
            .WithName("GetWaiverRanks")
            .WithSummary(
                "Get this week's waiver ranks of an expert panel with each league's availability"
            )
            .Produces<WaiverRanksDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        return app;
    }

    // Names only, in any case: a number is no panel, though Enum.TryParse would take it.
    private static ExpertPanel PanelOf(string? name)
    {
        if (name is null)
            return ExpertPanel.FantasyPros;
        var named = Enum.GetValues<ExpertPanel>()
            .Where(p => string.Equals(p.ToString(), name, StringComparison.OrdinalIgnoreCase))
            .Select(p => (ExpertPanel?)p)
            .FirstOrDefault();
        return named
            ?? throw new ArgumentException($"Unknown Expert panel '{name}'.", nameof(name));
    }
}
