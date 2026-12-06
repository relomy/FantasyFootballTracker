namespace FantasyFootball.Application.Players;

/// <summary>
/// Strategy for scoring how well a player candidate matches a search query.
/// </summary>
public interface IPlayerSearchRanker
{
    /// <summary>
    /// Scores how well a candidate matches <paramref name="query"/>.
    /// Keeps <paramref name="position"/> to slightly bias same-position matches.
    /// Activity is inferred from <paramref name="nflTeam"/> (e.g., RET/FA treated as inactive).
    /// </summary>
    int Score(string query, string fullName, string position, string nflTeam);
    string Normalize(string text);
    string ExtractLastName(string fullName);
}
