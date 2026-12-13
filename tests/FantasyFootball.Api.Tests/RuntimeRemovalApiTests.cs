using FantasyFootball.Api.Hosting;
using FantasyFootball.Api.Tests.TestLogging;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace FantasyFootball.Api.Tests;

/// <summary>The booted API stops itself once the .NET runtime it runs on is removed (#246).</summary>
public sealed class RuntimeRemovalApiTests : IDisposable
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(5);

    private readonly string _runtimeDirectory = Directory
        .CreateTempSubdirectory("fftracker-runtime-")
        .FullName;
    private readonly FakeTimeProvider _clock = new();
    private readonly InMemoryLoggerProvider _logs = new();
    private readonly TaskCompletionSource<bool> _terminated = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );

    [Fact]
    public async Task A_removed_runtime_stops_the_app_and_logs_the_folder()
    {
        await using var api = new ApiTestFactory { Clock = _clock };
        await using var app = Boot(api);
        var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();

        Directory.Delete(_runtimeDirectory);
        _clock.Advance(CheckInterval);

        Assert.True(lifetime.ApplicationStopping.IsCancellationRequested);
        var log = Assert.Single(_logs.Entries, e => e.Level == LogLevel.Critical);
        Assert.Contains(_runtimeDirectory, log.Message);
    }

    [Fact]
    public async Task An_intact_runtime_leaves_the_app_running()
    {
        await using var api = new ApiTestFactory { Clock = _clock };
        await using var app = Boot(api);
        var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();

        _clock.Advance(CheckInterval);

        Assert.False(lifetime.ApplicationStopping.IsCancellationRequested);
        Assert.DoesNotContain(_logs.Entries, e => e.Level == LogLevel.Critical);
    }

    [Fact]
    public async Task A_shutdown_that_does_not_finish_ends_the_process()
    {
        await using var api = new ApiTestFactory { Clock = _clock };
        await using var app = Boot(api);

        Directory.Delete(_runtimeDirectory);
        _clock.Advance(CheckInterval);
        // Longer than the host's own 30 second shutdown timeout.
        _clock.Advance(TimeSpan.FromSeconds(30));
        Assert.False(_terminated.Task.IsCompleted, "a graceful shutdown gets time to finish");
        _clock.Advance(TimeSpan.FromSeconds(30));

        Assert.True(await _terminated.Task.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    private WebApplicationFactory<Program> Boot(ApiTestFactory api)
    {
        var app = api.WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.AddProvider(_logs));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<RuntimeInstallation>();
                services.AddSingleton(
                    new RuntimeInstallation(_runtimeDirectory, () => _terminated.TrySetResult(true))
                );
            });
        });
        app.CreateClient().Dispose();
        return app;
    }

    public void Dispose()
    {
        _logs.Dispose();
        if (Directory.Exists(_runtimeDirectory))
            Directory.Delete(_runtimeDirectory);
    }
}
