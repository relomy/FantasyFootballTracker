using FantasyFootball.Application.Abstractions;
using FantasyFootball.Infrastructure.Providers.Sleeper;

namespace FantasyFootball.Api.Composition;

/// <summary>
/// Minimal resolver for now: maps well-known provider strings to concrete providers.
/// Extend as new providers are added (ESPN, etc.).
/// </summary>
public sealed class ProviderResolver(IServiceProvider sp) : IProviderResolver
{
    private readonly IServiceProvider _sp = sp;

    public IFantasyProvider? Resolve(string provider)
    {
        if (string.IsNullOrWhiteSpace(provider))
        {
            return null;
        }

        return provider.Trim().ToLowerInvariant() switch
        {
            "sleeper" => _sp.GetRequiredService<SleeperProvider>(),
            // "espn" => _sp.GetService<EspnProvider>(), // TODO when ESPN is added
            _ => null,
        };
    }
}
