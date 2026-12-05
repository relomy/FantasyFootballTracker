using System.Net;
using System.Net.Http.Json;
using FantasyFootball.Api.ErrorHandling;
using FantasyFootball.Api.Tests.TestLogging;
using FantasyFootball.Application.Errors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Api.Tests;

public class ExceptionLoggingTests
{
    [Theory]
    [InlineData(typeof(ValidationException), HttpStatusCode.BadRequest, LogLevel.Warning)]
    [InlineData(typeof(ArgumentException), HttpStatusCode.BadRequest, LogLevel.Warning)]
    [InlineData(typeof(FormatException), HttpStatusCode.BadRequest, LogLevel.Warning)]
    [InlineData(typeof(BadHttpRequestException), HttpStatusCode.BadRequest, LogLevel.Warning)]
    [InlineData(typeof(ProviderUnavailableException), HttpStatusCode.BadGateway, LogLevel.Warning)]
    [InlineData(
        typeof(TaskCanceledException),
        (HttpStatusCode)StatusCodes.Status499ClientClosedRequest,
        LogLevel.Information
    )]
    [InlineData(
        typeof(InvalidOperationException),
        HttpStatusCode.InternalServerError,
        LogLevel.Error
    )]
    public async Task GlobalExceptionMiddleware_logs_and_returns_expected_status(
        Type exceptionType,
        HttpStatusCode expectedStatus,
        LogLevel expectedLevel
    )
    {
        // Arrange: spin up a test server with our middleware
        using var loggerProvider = new InMemoryLoggerProvider();

        await using var baseFactory = new WebApplicationFactory<Program>();
        await using var factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(lb =>
            {
                lb.ClearProviders();
                lb.AddProvider(loggerProvider);
                lb.AddFilter("Microsoft", LogLevel.Warning); // drop Info-level framework logs
            });

            builder.Configure(app =>
            {
                app.UseRouting();
                app.UseGlobalProblemDetails();

                app.UseEndpoints(endpoints =>
                {
                    endpoints.MapGet(
                        "/",
                        () =>
                        {
                            throw (Exception)Activator.CreateInstance(exceptionType, "Boom!")!;
                        }
                    );
                });
            });
        });

        var client = factory.CreateClient();

        // Act
        var res = await client.GetAsync("/");
        var body = await res.Content.ReadFromJsonAsync<ProblemDetails>();

        // Assert: correct HTTP and ProblemDetails
        Assert.Equal(expectedStatus, res.StatusCode);
        Assert.NotNull(body);
        Assert.Contains("Boom!", body.Detail);

        // Assert: exactly ONE log from our global handler, at the expected level
        var handlerLogs = loggerProvider
            .Entries.Where(e => e.Category == "GlobalExceptionHandler")
            .ToList();

        var log = Assert.Single(handlerLogs);
        Assert.Equal(expectedLevel, log.Level);
        Assert.Contains("Boom!", log.Message);
    }
}
