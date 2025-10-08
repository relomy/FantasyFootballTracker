using System.Text.RegularExpressions;
using FantasyFootball.Application.Errors;

namespace FantasyFootball.Application.Validation;

/// <summary>
/// Simple, explicit rules so callers get 400 with clear detail:
/// - required
/// - length 3..40
/// - only letters, digits, hyphen, underscore
/// </summary>
public sealed partial class LeagueIdValidator : ILeagueValidator
{
    private static readonly Regex Allowed = AllowedRegex();

    public void ValidateLeagueId(string leagueId)
    {
        if (string.IsNullOrWhiteSpace(leagueId))
        {
            throw new ValidationException("leagueId is required.");
        }

        if (leagueId.Length is < 3 or > 40)
        {
            throw new ValidationException("leagueId must be between 3 and 40 characters.");
        }

        if (!Allowed.IsMatch(leagueId))
        {
            throw new ValidationException(
                "leagueId may contain only letters, digits, hyphen, or underscore."
            );
        }
    }

    [GeneratedRegex(@"^[A-Za-z0-9_-]+$")]
    private static partial Regex AllowedRegex();
}
