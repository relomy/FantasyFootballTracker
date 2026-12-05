using System.Diagnostics;
using FantasyFootball.Application.Errors;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FantasyFootball.Api.ErrorHandling;

public static class ExceptionMapping
{
    /// <summary>Registers a global exception handler that returns RFC7807 ProblemDetails.</summary>
    public static void UseGlobalProblemDetails(this IApplicationBuilder app)
    {
        app.UseExceptionHandler(errorApp =>
        {
            errorApp.Run(async context =>
            {
                var feature = context.Features.Get<IExceptionHandlerFeature>();
                var ex = feature?.Error;
                var loggerFactory = context.RequestServices.GetRequiredService<ILoggerFactory>();
                var log = loggerFactory.CreateLogger("GlobalExceptionHandler");

                var (status, title, level) = ex switch
                {
                    ValidationException => (
                        StatusCodes.Status400BadRequest,
                        "Validation failed",
                        LogLevel.Warning
                    ),
                    // Guard clause / resolver errors (e.g., unknown provider) → 400
                    ArgumentException or ArgumentOutOfRangeException or FormatException => (
                        StatusCodes.Status400BadRequest,
                        "Invalid argument",
                        LogLevel.Warning
                    ),
                    // Model binding / bad requests thrown by the framework → 400
                    BadHttpRequestException => (
                        StatusCodes.Status400BadRequest,
                        "Bad request",
                        LogLevel.Warning
                    ),
                    // A provider could not load league data (docs/adr/0004) → 502
                    ProviderUnavailableException => (
                        StatusCodes.Status502BadGateway,
                        "Provider unavailable",
                        LogLevel.Warning
                    ),
                    OperationCanceledException or TaskCanceledException => (
                        StatusCodes.Status499ClientClosedRequest, // non-standard
                        "Request canceled by the client",
                        LogLevel.Information
                    ),
                    _ => (
                        StatusCodes.Status500InternalServerError,
                        "Unexpected error",
                        LogLevel.Error
                    ),
                };

                // structured log with traceId
                var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
                log.Log(
                    level,
                    ex,
                    "{Title}: {Message} (traceId={TraceId})",
                    title,
                    ex?.Message,
                    traceId
                );

                var problem = new ProblemDetails
                {
                    Title = title,
                    Status = status,
                    Detail = ex?.Message,
                    Instance = context.Request.Path,
                };

                // Add helpful extensions
                problem.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;
                problem.Extensions["errorType"] = ex?.GetType().Name;

                context.Response.StatusCode = status;
                context.Response.ContentType = "application/problem+json";

                var jsonOpts = context
                    .RequestServices.GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>()
                    .Value.SerializerOptions;

                await context.Response.WriteAsJsonAsync(problem, jsonOpts);
            });
        });
    }
}
