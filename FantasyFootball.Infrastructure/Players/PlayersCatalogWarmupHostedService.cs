using FantasyFootball.Application.Players;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Players;

public sealed class PlayersCatalogWarmupHostedService(
    IPlayersCatalog catalog,
    ILogger<PlayersCatalogWarmupHostedService> log
) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await catalog.WarmAsync(cancellationToken);
            log.LogInformation("players catalog warmup complete");
        }
        catch (OperationCanceledException ex)
        {
            log.LogDebug(ex, "players catalog warmup was canceled");
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "players catalog warmup failed; will lazy-load on demand");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
