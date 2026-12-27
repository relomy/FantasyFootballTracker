namespace FantasyFootball.Application.Errors;

/// <summary>
/// Thrown when a known provider is switched off in configuration (for example
/// <c>Providers:Espn:Enabled</c> is false). It is an <see cref="ArgumentException"/> so the API
/// answers 400, and callers that list leagues can tell it from a provider that is enabled but failing.
/// </summary>
public sealed class ProviderNotEnabledException(string provider)
    : ArgumentException($"Provider '{provider}' is not enabled.", nameof(provider));
