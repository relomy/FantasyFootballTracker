using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.Services;
using FantasyFootball.Application.Trending;
using FantasyFootball.Application.Validation;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Api.Composition;

/// <summary>Maps the player routes: trending, a player, its ownership and name suggestions.</summary>
public static class PlayersEndpoint
{
    public static WebApplication MapPlayersEndpoint(this WebApplication app)
    {
        app.MapGet(
                "/api/trending/players",
                async Task<IResult> (
                    int? lookbackHours,
                    int? limit,
                    [FromServices] ITrendingPlayersService trending,
                    CancellationToken ct
                ) =>
                {
                    var query = TrendingQuery.Normalize(
                        new TrendingQuery(lookbackHours ?? 24, limit ?? 25)
                    );
                    var result = await trending.GetAsync(query, ct);
                    return Results.Ok(result);
                }
            )
            .WithName("GetTrendingPlayers")
            .WithSummary("Get cached Sleeper Adds and Drops trending players")
            .Produces<TrendingPlayersDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        app.MapGet(
                "/api/players/{playerId}/ownership",
                async Task<IResult> (
                    string playerId,
                    [FromServices] IPlayerOwnershipService ownership,
                    [FromServices] IPlayerIdValidator playerIdValidator,
                    CancellationToken ct
                ) =>
                {
                    playerIdValidator.ValidatePlayerId(playerId);

                    var results = await ownership.GetOwnershipAsync(playerId, ct);

                    return Results.Ok(results);
                }
            )
            .WithName("GetPlayerOwnership")
            .WithSummary(
                "Returns where a given player is rostered across configured leagues/providers"
            )
            .Produces<PlayerOwnershipDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapGet(
                "/api/players/{playerId}",
                async Task<IResult> (
                    string playerId,
                    [FromServices] IPlayersCatalog catalog,
                    [FromServices] IByeWeekSource byeWeeks,
                    [FromServices] IPlayerIdValidator playerIdValidator,
                    CancellationToken ct
                ) =>
                {
                    playerIdValidator.ValidatePlayerId(playerId);

                    var detail = await catalog.GetPlayerAsync(playerId, ct);
                    if (detail is null)
                        return EndpointProblems.NotFound(
                            "Player not found",
                            "ResourceNotFoundException"
                        );

                    var known = await byeWeeks.GetAsync(ct);
                    return Results.Ok(detail with { ByeWeek = known.ByeWeekOf(detail.NflTeam) });
                }
            )
            .WithName("GetPlayer")
            .WithSummary("Get player detail by id")
            .Produces<PlayerDetail>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapNextMatchup();

        app.MapGet(
                "/api/players/suggest",
                async Task<IResult> (
                    string q,
                    int? limit,
                    [FromServices] IPlayersCatalog catalog,
                    CancellationToken ct
                ) =>
                {
                    if (string.IsNullOrWhiteSpace(q))
                    {
                        return Results.Ok(Array.Empty<PlayerLite>());
                    }

                    var results = await catalog.SearchByNameAsync(q, limit ?? 10, ct);
                    return Results.Ok(results);
                }
            )
            .WithName("SuggestPlayers")
            .WithSummary("Lightweight player search from cached catalog")
            .Produces<IReadOnlyList<PlayerLite>>(StatusCodes.Status200OK);

        return app;
    }

    private static void MapNextMatchup(this WebApplication app)
    {
        app.MapGet(
                "/api/players/{playerId}/next-matchup",
                async Task<IResult> (
                    string playerId,
                    [FromServices] IPlayersCatalog catalog,
                    [FromServices] INextMatchupSource matchups,
                    [FromServices] IPlayerIdValidator playerIdValidator,
                    CancellationToken ct
                ) =>
                {
                    playerIdValidator.ValidatePlayerId(playerId);

                    var player = await catalog.GetPlayerAsync(playerId, ct);
                    if (player is null)
                        return EndpointProblems.NotFound(
                            "Player not found",
                            "ResourceNotFoundException"
                        );

                    return Results.Ok(
                        new NextMatchupDto(
                            await matchups.GetAsync(player.NflTeam, player.Position, ct)
                        )
                    );
                }
            )
            .WithName("GetPlayerNextMatchup")
            .WithSummary("Get who a player's NFL team plays next and that defense's rank")
            .Produces<NextMatchupDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
