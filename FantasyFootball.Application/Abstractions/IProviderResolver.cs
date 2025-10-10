namespace FantasyFootball.Application.Abstractions;

/// <summary>
/// Resolves a fantasy provider implementation by provider name (e.g., "sleeper").
/// </summary>
public interface IProviderResolver
{
    IFantasyProvider? Resolve(string provider);
}
