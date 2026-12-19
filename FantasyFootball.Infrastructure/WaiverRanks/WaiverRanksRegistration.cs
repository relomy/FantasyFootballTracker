using FantasyFootball.Application.WaiverRanks;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Providers.FantasyFootballers;
using FantasyFootball.Infrastructure.Providers.FantasyPros;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FantasyFootball.Infrastructure.WaiverRanks;

public static class WaiverRanksRegistration
{
    /// <summary>
    /// Registers the Waiver ranks module with the feed of each Expert panel. A feed's HTTP client
    /// has no retry policy: every request spends the panel's quota.
    /// </summary>
    public static IServiceCollection AddWaiverRanksModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.Configure<FantasyProsOptions>(configuration.GetSection("FantasyPros"));
        var fantasyPros = ExternalApiUrls.Require(configuration, ExternalApiUrls.FantasyPros);
        services
            .AddHttpClient(FantasyProsFeed.ClientName)
            .ConfigureHttpClient(http =>
            {
                http.BaseAddress = fantasyPros;
                http.Timeout = TimeSpan.FromSeconds(10);
            });
        services.AddSingleton<FantasyProsFeed>();
        services.AddSingleton<IExpertPanelFeed>(sp => sp.GetRequiredService<FantasyProsFeed>());
        var waiversPage = ExternalApiUrls.Require(
            configuration,
            ExternalApiUrls.FantasyFootballersWaivers
        );
        services
            .AddHttpClient(FantasyFootballersFeed.ClientName)
            .ConfigureHttpClient(http =>
            {
                // The Waiver Wire Rankings page itself: the feed asks for the empty path.
                http.BaseAddress = waiversPage;
                http.Timeout = TimeSpan.FromSeconds(10);
            });
        services.AddSingleton<IExpertPanelFeed, FantasyFootballersFeed>();
        services.AddSingleton<ExpertPanelRankings>(); // holds the 6 hour cache
        services.AddTransient<IWaiverRanks, WaiverRanksModule>();
        return services;
    }
}
