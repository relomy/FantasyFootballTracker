using System.Text.Json.Serialization;

namespace FantasyFootball.Application.Dtos;

/// <summary>
/// The viewer's opponent for the current matchup week (GLOSSARY.md "Matchup"). <see cref="Opponent"/>
/// is null when the provider has no pairing for the team, for example before the schedule is set, on a
/// bye or outside the season; that is neutral, never an error. <see cref="Week"/> is the
/// provider's matchup week, null when it names none.
/// </summary>
public sealed record MatchupDto
{
    [JsonConstructor]
    private MatchupDto(int? week, TeamDto? opponent, IReadOnlyList<PlayerDto> starters)
    {
        Week = week;
        Opponent = opponent;
        Starters = starters;
    }

    public int? Week { get; }
    public TeamDto? Opponent { get; }
    public IReadOnlyList<PlayerDto> Starters { get; }

    /// <summary>The viewer plays <paramref name="opponent"/> in <paramref name="week"/>.</summary>
    public static MatchupDto Paired(
        int? week,
        TeamDto opponent,
        IReadOnlyList<PlayerDto> starters
    ) => new(week, opponent, starters);

    /// <summary>No pairing found, for <paramref name="week"/> when the provider named one.</summary>
    public static MatchupDto None(int? week = null) => new(week, null, []);

    /// <summary>The same pairing with each of the opponent's starters passed through <paramref name="map"/>.</summary>
    public MatchupDto MapStarters(Func<PlayerDto, PlayerDto> map) =>
        new(Week, Opponent, Starters.Select(map).ToList());
}
