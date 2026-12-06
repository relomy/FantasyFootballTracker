using System.Text.RegularExpressions;
using FantasyFootball.Application.Errors;

namespace FantasyFootball.Application.Validation;

/// <summary>
/// Very light guard: non-empty, at most 64 chars, and limited charset (letters, digits, '-', '_').
/// We keep this permissive to support Sleeper ("4046", "p-101") and future providers.
/// </summary>
public sealed class PlayerIdValidator : IPlayerIdValidator
{
    private static readonly Regex Allowed = new(
        @"^[A-Za-z0-9\-_]+$",
        RegexOptions.Compiled,
        TimeSpan.FromSeconds(1)
    );

    public void ValidatePlayerId(string playerId)
    {
        if (string.IsNullOrWhiteSpace(playerId))
        {
            throw new ValidationException("PlayerId must be provided.");
        }

        if (playerId.Length > 64)
        {
            throw new ValidationException("PlayerId is too long.");
        }

        if (!Allowed.IsMatch(playerId))
        {
            throw new ValidationException("PlayerId contains invalid characters.");
        }
    }
}
