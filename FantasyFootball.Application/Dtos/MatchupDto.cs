namespace FantasyFootball.Application.Dtos;

/// <summary>
/// The viewer's opponent for the current matchup week (GLOSSARY.md "Matchup"). <paramref name="Opponent"/>
/// is null when the provider has no pairing for the team, for example before the schedule is set, on a
/// bye or outside the season; that is neutral, never an error. <paramref name="Week"/> is the
/// provider's matchup week, null when it names none.
/// </summary>
public sealed record MatchupDto(int? Week, TeamDto? Opponent, IReadOnlyList<PlayerDto> Starters)
{
    /// <summary>No pairing found, for <paramref name="week"/> when the provider named one.</summary>
    public static MatchupDto None(int? week = null) => new(week, null, []);
}
