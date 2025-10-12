using FantasyFootball.Application.Errors;

namespace FantasyFootball.Application.Validation;

/// <summary>
/// Enforces supported fantasy platforms. Extend when adding ESPN/Yahoo/etc.
/// </summary>
public sealed class ProviderValidator : IProviderValidator
{
    // single source of truth for supported providers
    private static readonly HashSet<string> Supported = new(StringComparer.OrdinalIgnoreCase)
    {
        "sleeper",
        // "espn", // enable later
    };

    public void ValidateProvider(string provider)
    {
        if (string.IsNullOrWhiteSpace(provider))
        {
            throw new ValidationException("Provider must be provided.");
        }

        var normalized = provider.Trim().ToLowerInvariant();

        if (!Supported.Contains(normalized))
        {
            var supportedList = string.Join(", ", Supported.OrderBy(p => p));
            throw new ValidationException(
                $"Unsupported provider '{provider.Trim()}'. Supported values: {supportedList}"
            );
        }
    }
}
