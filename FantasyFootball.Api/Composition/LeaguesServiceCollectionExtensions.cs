using FantasyFootball.Application.Configuration;

namespace FantasyFootball.Api.Composition;

public static class LeaguesServiceCollectionExtensions
{
    /// <summary>
    /// Binds <see cref="LeaguesOptions"/> from "Leagues". A non-empty, comma-separated
    /// LEAGUE_IDS_SLEEPER or LEAGUE_IDS_ESPN (host-config.env) then replaces that provider's whole
    /// list. Leagues__sleeper__0-style keys would merge by index with the JSON array instead, leaving
    /// its extra elements in the list.
    /// </summary>
    public static IServiceCollection AddLeaguesOptions(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.Configure<LeaguesOptions>(configuration.GetSection("Leagues"));
        services.PostConfigure<LeaguesOptions>(options =>
        {
            foreach (var provider in new[] { "sleeper", "espn" })
            {
                var ids = configuration[$"LEAGUE_IDS_{provider.ToUpperInvariant()}"]
                    ?.Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                    );
                if (ids is { Length: > 0 })
                {
                    options[provider] = [.. ids];
                }
            }
        });
        return services;
    }
}
