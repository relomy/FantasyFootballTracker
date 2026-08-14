namespace FantasyFootball.Application.Validation;

public interface IWeekValidator
{
    /// <summary>Parses and validates the raw "week" query value. Returns null when omitted; throws on malformed/negative input.</summary>
    int? ValidateWeek(string? weekRaw);
}
