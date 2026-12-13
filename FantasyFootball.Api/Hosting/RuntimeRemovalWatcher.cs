namespace FantasyFootball.Api.Hosting;

/// <summary>The .NET runtime this process runs on, and how to end the process outright.</summary>
/// <param name="Directory">The folder the runtime was loaded from.</param>
/// <param name="Terminate">Ends the process without a graceful shutdown.</param>
public sealed record RuntimeInstallation(string Directory, Action Terminate);

/// <summary>
/// Stops the app once the runtime folder is gone. A .NET upgrade removes the folder under a running
/// process, which then fails on every assembly it has not loaded yet; launchd's KeepAlive starts a
/// fresh process.
/// </summary>
public sealed class RuntimeRemovalWatcher(
    RuntimeInstallation runtime,
    TimeProvider clock,
    IHostApplicationLifetime lifetime,
    ILogger<RuntimeRemovalWatcher> log
) : IHostedService, IDisposable
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(5);

    // Longer than the host's own 30 second shutdown timeout.
    private static readonly TimeSpan ShutdownGrace = TimeSpan.FromMinutes(1);
    private ITimer? _timer;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _timer = clock.CreateTimer(_ => Check(), null, CheckInterval, CheckInterval);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Dispose();
        return Task.CompletedTask;
    }

    public void Dispose() => _timer?.Dispose();

    private void Check()
    {
        if (System.IO.Directory.Exists(runtime.Directory))
            return;

        Dispose();
        log.LogCritical(
            "The .NET runtime folder {RuntimeDirectory} has been removed; stopping so the API can be restarted.",
            runtime.Directory
        );
        // A shutdown that needs a removed assembly may hang. This wait is deliberately never
        // cancelled: a shutdown that finishes ends the process first.
        _ = Task.Delay(ShutdownGrace, clock)
            .ContinueWith(_ => runtime.Terminate(), TaskScheduler.Default);
        lifetime.StopApplication();
    }
}
