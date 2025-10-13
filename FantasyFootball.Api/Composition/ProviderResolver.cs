using FantasyFootball.Application.Abstractions;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Providers.Sleeper;

namespace FantasyFootball.Api.Composition;

/// <summary>
/// Minimal resolver for now: maps well-known provider strings to concrete providers.
/// Extend as new providers are added (ESPN, etc.).
/// </summary>
public sealed class ProviderResolver(IServiceProvider sp) : IProviderResolver
{
    private readonly IServiceProvider _sp = sp;

    public IFantasyProvider Resolve(string provider)
    {
        if (string.IsNullOrWhiteSpace(provider))
        {
            throw new ArgumentException("Provider is required.", nameof(provider));
        }

        return provider.Trim().ToLowerInvariant() switch
        {
            // GetRequiredService will throw if misconfigured; that's OK (mapped to 400).
            "sleeper" => _sp.GetRequiredService<SleeperProvider>(),
            // ESPN is feature-flagged: if not registered, GetRequiredService throws.
            "espn" => _sp.GetRequiredService<EspnProvider>(),
            _ => throw new ArgumentException($"Unknown provider '{provider}'.", nameof(provider)),
        };
    }
}
