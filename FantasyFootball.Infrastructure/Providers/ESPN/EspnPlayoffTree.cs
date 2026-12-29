using System.Text.Json;
using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// The championship bracket's rounds, earliest first. ESPN lists a round's games only once the
/// round before has ended, so the rounds to come are worked out from the games it does list.
/// </summary>
internal static class EspnPlayoffTree
{
    public static List<List<EspnPlayoffGame>> Build(EspnPlayoffSeason season)
    {
        var size = 2;
        while (size < season.PlayoffTeams)
            size *= 2;

        var rounds = new List<List<EspnPlayoffGame>> { FirstRound(season, size) };
        for (var games = size / 4; games > 0; games /= 2)
        {
            var period = season.RegularPeriods + rounds.Count + 1;
            rounds.Add(NextRound(season, rounds[^1], period, games));
        }

        OrderByFeeding(rounds);
        return rounds;
    }

    private static List<EspnPlayoffGame> FirstRound(EspnPlayoffSeason season, int size)
    {
        var entries = Expect(season.BracketGames(season.RegularPeriods + 1), size / 2);
        var positions = SeedPositions(size);
        return entries
            .Select(e => EspnPlayoffGame.Listed(season, e, season.Seed))
            .OrderBy(g => positions.IndexOf(g.TeamIds.Min(season.Seed)))
            .ToList();
    }

    private static IReadOnlyList<EspnPlayoffEntry> Expect(
        IReadOnlyList<EspnPlayoffEntry> entries,
        int games
    ) =>
        entries.Count == games
            ? entries
            : throw new JsonException(
                $"ESPN lists {entries.Count} bracket games where {games} belong."
            );

    // The seeds top to bottom as a bracket prints them: 1, 8, 5, 4, 3, 6, 7, 2 for eight.
    private static List<int> SeedPositions(int size)
    {
        List<int> seeds = [1];
        while (seeds.Count < size)
        {
            var sum = (seeds.Count * 2) + 1;
            seeds = seeds
                .SelectMany((s, i) => i % 2 == 0 ? new[] { s, sum - s } : [sum - s, s])
                .ToList();
        }
        return seeds;
    }

    private static List<EspnPlayoffGame> NextRound(
        EspnPlayoffSeason season,
        List<EspnPlayoffGame> before,
        int period,
        int games
    )
    {
        var listed = season.BracketGames(period);
        if (listed.Count > 0)
            return ListedRound(season, before, Expect(listed, games));
        // Reseeding only matters while there is more than one game to share teams between.
        return season.Reseed && games > 1
            ? Reseeded(season, before, period, games)
            : Fixed(season, before, period);
    }

    private static List<EspnPlayoffGame> ListedRound(
        EspnPlayoffSeason season,
        List<EspnPlayoffGame> before,
        IReadOnlyList<EspnPlayoffEntry> entries
    )
    {
        int FeederIndex(int teamId) => before.FindIndex(g => g.TeamIds.Contains(teamId));

        return entries
            .Select(e => EspnPlayoffGame.Listed(season, e, FeederIndex))
            .Select(g => (Game: g, At: g.TeamIds.Select(FeederIndex).Where(i => i >= 0).ToList()))
            .OrderBy(x => x.At.DefaultIfEmpty(int.MaxValue).Min())
            .Select(x => x.Game.WithFeeders(x.At.Select(i => before[i]).ToList()))
            .ToList();
    }

    private static List<EspnPlayoffGame> Fixed(
        EspnPlayoffSeason season,
        List<EspnPlayoffGame> before,
        int period
    ) =>
        before
            .Chunk(2)
            .Select(pair =>
                EspnPlayoffGame
                    .ToCome(
                        period,
                        pair.Select(g => g.Sends(PlayoffOutcome.Winner, season)).ToArray()
                    )
                    .WithFeeders(pair)
            )
            .ToList();

    private static List<EspnPlayoffGame> Reseeded(
        EspnPlayoffSeason season,
        List<EspnPlayoffGame> before,
        int period,
        int games
    )
    {
        var through = before
            .Select(g => (From: g, Spot: g.Sends(PlayoffOutcome.Winner, season)))
            .Where(x => x.Spot is EspnSpot.Team)
            .OrderBy(x => season.Seed(((EspnSpot.Team)x.Spot).TeamId))
            .ToList();

        // Everyone is known: the best seed left plays the worst.
        if (through.Count == before.Count)
            return Enumerable
                .Range(0, games)
                .Select(i => new[] { through[i], through[^(i + 1)] })
                .Select(pair =>
                    EspnPlayoffGame
                        .ToCome(period, pair.Select(x => x.Spot).ToArray())
                        .WithFeeders(pair.Select(x => x.From).ToList())
                )
                .ToList();

        // Until then only the byes, the best seeds of all, have a known place.
        var byes = through.Where(x => x.From.IsBye).Select(x => x.Spot).ToList();
        return Enumerable
            .Range(0, games)
            .Select(i =>
                EspnPlayoffGame.ToCome(
                    period,
                    i < byes.Count ? byes[i] : new EspnSpot.Open(),
                    new EspnSpot.Open()
                )
            )
            .ToList();
    }

    // Puts each round's games beside the games they feed, working back from the final.
    private static void OrderByFeeding(List<List<EspnPlayoffGame>> rounds)
    {
        for (var i = rounds.Count - 1; i > 0; i--)
        {
            var feeders = rounds[i].SelectMany(g => g.From).Distinct().ToList();
            rounds[i - 1] = feeders.Union(rounds[i - 1]).ToList();
        }
    }
}
