using System.Text.Json.Serialization;

namespace FantasyFootball.Application.Dtos;

/// <summary>
/// The viewer's opponent for the current matchup week (GLOSSARY.md "Matchup"). <see cref="Opponent"/>
/// is null when the provider has no pairing for the team, for example before the schedule is set, on a
/// bye or outside the season; that is neutral, never an error. <see cref="Week"/> is the
/// provider's matchup week, null when it names none. <see cref="Scores"/> is null when there is no
/// pairing or the provider offers no scores.
/// </summary>
public sealed record MatchupDto
{
    [JsonConstructor]
    private MatchupDto(
        int? week,
        TeamDto? opponent,
        IReadOnlyList<PlayerDto> starters,
        MatchupScores? scores
    )
    {
        Week = week;
        Opponent = opponent;
        Starters = starters;
        Scores = scores;
    }

    public int? Week { get; }
    public TeamDto? Opponent { get; }
    public IReadOnlyList<PlayerDto> Starters { get; }
    public MatchupScores? Scores { get; }

    /// <summary>The viewer plays <paramref name="opponent"/> in <paramref name="week"/>.</summary>
    public static MatchupDto Paired(
        int? week,
        TeamDto opponent,
        IReadOnlyList<PlayerDto> starters,
        MatchupScores? scores = null
    ) => new(week, opponent, starters, scores);

    /// <summary>No pairing found, for <paramref name="week"/> when the provider named one.</summary>
    public static MatchupDto None(int? week = null) => new(week, null, [], null);

    /// <summary>The same pairing with each of the opponent's starters passed through <paramref name="map"/>.</summary>
    public MatchupDto MapStarters(Func<PlayerDto, PlayerDto> map) =>
        new(Week, Opponent, Starters.Select(map).ToList(), Scores);
}

/// <summary>The two teams' scores; each null while there is no score to show.</summary>
public sealed record MatchupScores(decimal? Yours, decimal? Theirs);
