using FantasyFootball.Application.Errors;

namespace FantasyFootball.Application.Validation;

/// <summary>
/// Explicit re-validation of the "week" query parameter (not implicit int? model-binding,
/// which silently maps a failed parse to null instead of erroring).
/// </summary>
public sealed class WeekValidator : IWeekValidator
{
    public int? ValidateWeek(string? weekRaw)
    {
        if (string.IsNullOrWhiteSpace(weekRaw))
        {
            return null;
        }

        if (!int.TryParse(weekRaw, out var week))
        {
            throw new ValidationException("week must be an integer.");
        }

        if (week < 0)
        {
            throw new ValidationException("week must be greater than or equal to 0.");
        }

        return week;
    }
}
