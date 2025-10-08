namespace FantasyFootball.Application.Validation;

public interface ILeagueValidator
{
    /// <summary>Throws if the leagueId is invalid.</summary>
    void ValidateLeagueId(string leagueId);
}
