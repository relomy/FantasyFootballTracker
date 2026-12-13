using System.Runtime.InteropServices;
using FantasyFootball.Api.Hosting;

namespace FantasyFootball.Api.Composition;

public static class RuntimeRemovalWatcherServiceCollectionExtensions
{
    public static IServiceCollection AddRuntimeRemovalWatcher(this IServiceCollection services)
    {
        services.AddSingleton(
            new RuntimeInstallation(
                RuntimeEnvironment.GetRuntimeDirectory(),
                () => Environment.FailFast("Shutdown after .NET runtime removal did not finish.")
            )
        );
        return services.AddHostedService<RuntimeRemovalWatcher>();
    }
}
