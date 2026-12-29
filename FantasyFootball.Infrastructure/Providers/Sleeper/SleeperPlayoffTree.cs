using System.Text.Json;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>One side of a game: a team, or the outcome of the game that will send one.</summary>
internal sealed record SleeperSide(int? RosterId, PlayoffOutcome? Outcome, int? FromMatch);

/// <summary>
/// One game of the bracket or of the placement games. A bye, which Sleeper's bracket leaves out,
/// has one side.
/// </summary>
internal sealed class SleeperGame
{
    public int? Match { get; init; }
    public int Round { get; init; }
    public int? Place { get; init; }
    public int? Winner { get; init; }
    public IReadOnlyList<SleeperSide> Sides { get; init; } = [];

    /// <summary>The bracket games of the round before that fill the sides, top to bottom.</summary>
    public List<SleeperGame> From { get; } = [];

    public string Id { get; set; } = "";
    public bool IsBye => Sides.Count == 1;
}

/// <summary>
/// The championship bracket is the final (<c>p</c> 1) and the games whose winners lead to it; every
/// other game of the winners bracket is a placement game.
/// </summary>
internal sealed record SleeperPlayoffTree(
    IReadOnlyList<IReadOnlyList<SleeperGame>> Rounds,
    IReadOnlyList<SleeperGame> PlacementGames
)
{
    public static SleeperPlayoffTree Build(IReadOnlyList<SleeperBracketGame> games, int roundCount)
    {
        // A repeated match or a round outside the bracket cannot be placed.
        if (
            games.Any(g => g is null || g.r < 1 || g.r > roundCount)
            || games.DistinctBy(g => g.m).Count() != games.Count
        )
            throw Unreadable();
        var byMatch = games.ToDictionary(g => g.m, Game);
        var rounds = Enumerable.Range(0, roundCount).Select(_ => new List<SleeperGame>()).ToList();

        var finals = byMatch.Values.Where(g => g.Place == 1).ToList();
        if (finals is not [var final] || final.Round != roundCount)
            throw Unreadable();
        Visit(final, byMatch, rounds);

        // Each round has half the games of the one before, byes counted.
        if (rounds.Where((r, i) => r.Count != 1 << (roundCount - 1 - i)).Any())
            throw Unreadable();

        var placements = byMatch
            .Values.Except(rounds.SelectMany(r => r))
            .OrderBy(g => g.Round)
            .ThenBy(g => g.Place ?? int.MaxValue)
            .ThenBy(g => g.Match)
            .ToList();

        for (var i = 0; i < rounds.Count; i++)
            Name(rounds[i], $"r{i + 1}g");
        Name(placements, "p");
        return new SleeperPlayoffTree(rounds, placements);
    }

    private static void Name(List<SleeperGame> games, string prefix)
    {
        for (var i = 0; i < games.Count; i++)
            games[i].Id = $"{prefix}{i + 1}";
    }

    // Top side first, so each round lists its games in the order of the games they feed.
    private static void Visit(
        SleeperGame game,
        Dictionary<int, SleeperGame> byMatch,
        List<List<SleeperGame>> rounds
    )
    {
        rounds[game.Round - 1].Add(game);
        foreach (var side in game.Sides)
        {
            if (FeederOf(game, side, byMatch) is not { } feeder)
                continue;
            game.From.Add(feeder);
            Visit(feeder, byMatch, rounds);
        }
    }

    private static SleeperGame? FeederOf(
        SleeperGame game,
        SleeperSide side,
        Dictionary<int, SleeperGame> byMatch
    )
    {
        if (side.FromMatch is { } match)
        {
            return
                side.Outcome == PlayoffOutcome.Winner
                && byMatch.TryGetValue(match, out var feeder)
                && feeder.Round == game.Round - 1
                ? feeder
                : throw Unreadable();
        }

        // A team that first appears in round 2 sat round 1 out.
        return game.Round == 2 ? new SleeperGame { Round = 1, Sides = [side] } : null;
    }

    private static SleeperGame Game(SleeperBracketGame game) =>
        new()
        {
            Match = game.m,
            Round = game.r,
            Place = game.p,
            Winner = game.w,
            Sides = [Side(game.t1, game.t1_from), Side(game.t2, game.t2_from)],
        };

    // Sleeper sends a side's team as a number; its documentation also allows the feeding link there.
    private static SleeperSide Side(JsonElement? team, SleeperBracketFrom? from)
    {
        var rosterId = RosterIdIn(team);
        from ??= team is { ValueKind: JsonValueKind.Object } link
            ? link.Deserialize<SleeperBracketFrom>()
            : null;
        return from switch
        {
            { w: { } won } => new(rosterId, PlayoffOutcome.Winner, won),
            { l: { } lost } => new(rosterId, PlayoffOutcome.Loser, lost),
            _ => rosterId is null ? throw Unreadable() : new(rosterId, null, null),
        };
    }

    // Null when the side holds no team yet: nothing, or the feeding link.
    private static int? RosterIdIn(JsonElement? team) =>
        team switch
        {
            null or { ValueKind: JsonValueKind.Object } => null,
            { ValueKind: JsonValueKind.Number } n when n.TryGetInt32(out var id) => id,
            _ => throw Unreadable(),
        };

    private static ProviderUnavailableException Unreadable() =>
        new("Sleeper's playoff bracket has a shape that could not be read.");
}
