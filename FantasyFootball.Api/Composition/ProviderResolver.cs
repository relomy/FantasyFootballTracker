using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Errors;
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
            // Sleeper is always registered. A missing registration is a wiring bug: GetRequiredService
            // throws InvalidOperationException, which ExceptionMapping leaves unmapped (→ 500).
            "sleeper" => _sp.GetRequiredService<SleeperProvider>(),
            // ESPN is feature-flagged: when it is not registered the provider is not enabled (→ 400).
            "espn" => RequireEnabled<EspnProvider>("espn"),
            _ => throw new ArgumentException($"Unknown provider '{provider}'.", nameof(provider)),
        };
    }

    private T RequireEnabled<T>(string provider)
        where T : class => _sp.GetService<T>() ?? throw new ProviderNotEnabledException(provider);
}
