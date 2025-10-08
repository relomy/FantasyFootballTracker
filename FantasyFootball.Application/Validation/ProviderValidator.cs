using FantasyFootball.Application.Errors;

namespace FantasyFootball.Application.Validation;

/// <summary>
/// Enforces supported fantasy platforms. Extend when adding ESPN/Yahoo/etc.
/// </summary>
public sealed class ProviderValidator : IProviderValidator
{
    private static readonly HashSet<string> Supported = new(StringComparer.OrdinalIgnoreCase)
    {
        "sleeper",
    };

    public void ValidateProvider(string provider)
    {
        if (string.IsNullOrWhiteSpace(provider))
        {
            throw new ValidationException("provider is required.");
        }

        if (!Supported.Contains(provider))
        {
            throw new ValidationException(
                $"Unsupported provider '{provider}'. Supported values: {string.Join(", ", Supported)}"
            );
        }
    }
}
