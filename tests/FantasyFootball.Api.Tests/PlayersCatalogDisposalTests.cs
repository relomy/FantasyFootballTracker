using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Players;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Api.Tests;

// Program.cs registers the catalog inline (no extension method to call), so this MIRRORS that
// registration: the concrete singleton plus an IPlayersCatalog alias resolving the same instance.
// Keep the two in step if Program.cs changes.
public class PlayersCatalogDisposalTests
{
    private static ServiceProvider BuildProviderLikeProgramCs()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpClient();
        services.AddSingleton(Options.Create(new SleeperStoreOptions()));
        services.AddSingleton<IPlayerSearchRanker, FuzzyPlayerSearchRanker>();
        services.AddSingleton<SleeperPlayersCatalog>();
        services.AddSingleton<IPlayersCatalog>(sp =>
            sp.GetRequiredService<SleeperPlayersCatalog>()
        );
        return services.BuildServiceProvider();
    }

    // The interface alias resolves the container-owned singleton, so disposing the container
    // releases the catalog's gate; nothing else needs to own its disposal.
    [Fact]
    public async Task Disposing_the_provider_disposes_the_shared_catalog()
    {
        var provider = BuildProviderLikeProgramCs();
        var catalog = provider.GetRequiredService<SleeperPlayersCatalog>();
        Assert.Same(catalog, provider.GetRequiredService<IPlayersCatalog>());

        await provider.DisposeAsync();

        // Disposed gate: any use throws ObjectDisposedException.
        await Assert.ThrowsAsync<ObjectDisposedException>(() => catalog.WarmAsync());
    }
}
