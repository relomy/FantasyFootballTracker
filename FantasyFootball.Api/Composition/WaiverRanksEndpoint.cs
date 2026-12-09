using System.Text.Json;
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
                ) =>
                    ParsePanel(panel) is { } expertPanel
                        ? Results.Ok(await waiverRanks.GetAsync(expertPanel, ct))
                        : Results.Problem(
                            title: "Unknown Expert panel",
                            detail: $"Unknown Expert panel '{panel}'. Ask for {PanelNames}.",
                            statusCode: StatusCodes.Status400BadRequest
                        )
            )
            .WithName("GetWaiverRanks")
            .WithSummary(
                "Get this week's waiver ranks of an expert panel with each league's availability"
            )
            .Produces<WaiverRanksDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        return app;
    }

    // The names as the wire spells them.
    private static string PanelNames =>
        string.Join(
            " or ",
            Enum.GetNames<ExpertPanel>().Select(JsonNamingPolicy.CamelCase.ConvertName)
        );

    // Names only, in any case: a number is no panel, though Enum.TryParse would take it. A missing
    // panel is FantasyPros; an unknown one is null.
    private static ExpertPanel? ParsePanel(string? name)
    {
        if (name is null)
            return ExpertPanel.FantasyPros;
        return Enum.GetValues<ExpertPanel>()
            .Select(p => (ExpertPanel?)p)
            .FirstOrDefault(p =>
                string.Equals(p.ToString(), name, StringComparison.OrdinalIgnoreCase)
            );
    }
}
