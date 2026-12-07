using System.Globalization;
using FantasyFootball.Application.Errors;

namespace FantasyFootball.Application.Validation;

/// <summary>
/// Validates the activity feed's "weeks" query parameter: how many NFL weeks, the current one
/// included, the feed covers.
/// </summary>
public static class ActivityWeeksValidator
{
    public const int Default = 2;
    public const int Max = 4;

    public static int Validate(string? weeksRaw)
    {
        if (string.IsNullOrWhiteSpace(weeksRaw))
            return Default;

        if (
            !int.TryParse(weeksRaw, NumberStyles.None, CultureInfo.InvariantCulture, out var weeks)
            || weeks is < 1 or > Max
        )
        {
            throw new ValidationException($"weeks must be an integer from 1 to {Max}.");
        }

        return weeks;
    }
}
