using System.Text.Json.Serialization;

namespace FantasyFootball.Application.Dtos;

/// <summary>
/// A league's playoffs (GLOSSARY.md "Playoff bracket"), not tied to a provider's shape. A null
/// <see cref="Bracket"/> means the playoffs have not started, or the provider shows none.
/// </summary>
public sealed record PlayoffsDto(PlayoffBracketDto? Bracket);

/// <summary>The rounds earliest first, then the placement games between playoff teams.</summary>
public sealed record PlayoffBracketDto(
    IReadOnlyList<PlayoffRoundDto> Rounds,
    IReadOnlyList<PlayoffGameDto> PlacementGames
);

/// <summary>Where a round or game stands in time. It says nothing about who won.</summary>
public enum PlayoffStatus
{
    Upcoming,
    Live,
    Final,
}

/// <summary>One column of the bracket, its games top to bottom.</summary>
public sealed record PlayoffRoundDto(
    IReadOnlyList<int> Weeks,
    PlayoffStatus Status,
    IReadOnlyList<PlayoffGameDto> Games
);

/// <summary>
/// One game. A bye has a single spot. <see cref="WinnerTeamId"/> is set only when the provider
/// names a winner. <see cref="ThisWeek"/> is true while the game belongs to the provider's current
/// week and is not over. <see cref="From"/> lists the games of the round before that fill its spots, top
/// to bottom. <see cref="Place"/> is the finishing place a placement game decides, when certain.
/// </summary>
public sealed record PlayoffGameDto(
    string Id,
    IReadOnlyList<int> Weeks,
    PlayoffStatus Status,
    bool ThisWeek,
    int? Place,
    IReadOnlyList<PlayoffSpotDto> Spots,
    string? WinnerTeamId,
    IReadOnlyList<string> From
);

public enum PlayoffSpotKind
{
    Team,
    Awaited,
    Open,
}

public enum PlayoffOutcome
{
    Winner,
    Loser,
}

/// <summary>
/// One side of a game: a team, the winner or loser of an earlier bracket game still to be
/// decided, or a spot with no known feeding game.
/// </summary>
public sealed record PlayoffSpotDto
{
    [JsonConstructor]
    private PlayoffSpotDto(
        PlayoffSpotKind kind,
        string? teamId,
        string? name,
        int? seed,
        decimal? score,
        PlayoffOutcome? outcome,
        string? gameId
    )
    {
        Kind = kind;
        TeamId = teamId;
        Name = name;
        Seed = seed;
        Score = score;
        Outcome = outcome;
        GameId = gameId;
    }

    public PlayoffSpotKind Kind { get; }
    public string? TeamId { get; }
    public string? Name { get; }
    public int? Seed { get; }
    public decimal? Score { get; }
    public PlayoffOutcome? Outcome { get; }
    public string? GameId { get; }

    /// <summary>
    /// A known team; <paramref name="score"/> is null before its game has a score, and
    /// <paramref name="seed"/> when the bracket's seeds are not known.
    /// </summary>
    public static PlayoffSpotDto Team(string teamId, string name, int? seed, decimal? score) =>
        new(PlayoffSpotKind.Team, teamId, name, seed, score, null, null);

    /// <summary>The <paramref name="outcome"/> of the bracket game <paramref name="gameId"/>.</summary>
    public static PlayoffSpotDto Awaited(PlayoffOutcome outcome, string gameId) =>
        new(PlayoffSpotKind.Awaited, null, null, null, null, outcome, gameId);

    /// <summary>To be decided.</summary>
    public static PlayoffSpotDto Open() =>
        new(PlayoffSpotKind.Open, null, null, null, null, null, null);
}
