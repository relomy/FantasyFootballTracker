using System.Net;
using System.Net.Http.Json;
using FantasyFootball.Api.ErrorHandling;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Validation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Api.Tests;

public class OwnershipApiTests
{
    private static async Task<HttpClient> CreateAppAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();

        // Quiet test logging
        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(LogLevel.Warning); // drop Info/Debug
        builder.Logging.AddFilter(
            "Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware",
            LogLevel.None
        );
        builder.Logging.AddFilter("GlobalExceptionHandler", LogLevel.None);

        // Services
        builder.Services.AddRouting();
        builder.Services.AddSingleton<IPlayerIdValidator, PlayerIdValidator>();
        builder.Services.AddSingleton<IPlayerOwnershipService>(new StubOwnershipService());

        var app = builder.Build();

        // 👇 important: this turns thrown ValidationException into 400 ProblemDetails
        app.UseGlobalProblemDetails(); // same extension you use in Program.cs

        app.MapGet(
            "/api/players/{playerId}/ownership",
            async (
                string playerId,
                IPlayerIdValidator validator,
                IPlayerOwnershipService service
            ) =>
            {
                validator.ValidatePlayerId(playerId); // throws -> middleware converts to 400
                var dto = await service.GetOwnershipAsync(playerId);
                return Results.Ok(dto);
            }
        );

        await app.StartAsync();
        return app.GetTestClient();
    }

    [Fact]
    public async Task Ownership_invalid_playerId_returns_400()
    {
        var client = await CreateAppAsync();

        var res = await client.GetAsync("/api/players/ /ownership");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);

        var contentType = res.Content.Headers.ContentType?.MediaType ?? "";
        Assert.Contains("json", contentType);
    }

    [Fact]
    public async Task Ownership_valid_playerId_returns_200_with_payload()
    {
        var client = await CreateAppAsync();

        var dto = await client.GetFromJsonAsync<PlayerOwnershipDto>("/api/players/4046/ownership");

        Assert.NotNull(dto);
        Assert.Equal("4046", dto.PlayerId);
        Assert.NotNull(dto.FullName);
        Assert.NotNull(dto.Ownerships);
    }

    private sealed class StubOwnershipService : IPlayerOwnershipService
    {
        public Task<PlayerOwnershipDto> GetOwnershipAsync(
            string playerId,
            CancellationToken ct = default
        )
        {
            var dto = new PlayerOwnershipDto(
                PlayerId: playerId,
                FullName: playerId,
                Ownerships: new[]
                {
                    new PlayerOwnershipEntryDto(
                        Provider: "sleeper",
                        LeagueId: "L1",
                        LeagueName: "Test League",
                        TeamId: null,
                        TeamName: null,
                        OwnerName: null,
                        LeagueAvailability: LeagueAvailabilityDto.FreeAgent
                    ),
                }
            );
            return Task.FromResult(dto);
        }
    }
}
