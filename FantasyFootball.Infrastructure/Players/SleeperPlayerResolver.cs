using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Players;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Players;

public sealed class SleeperPlayerResolver(
    SleeperPlayersCatalog catalog,
    IPlayerSearchRanker ranker,
    ILogger<SleeperPlayerResolver> logger
) : IPlayerResolver
{
    private const int MinAcceptScore = 60;

    // Namesakes are candidates whose name equals the query once Jr./Sr./II-V are stripped from both
    // sides, so "Kenneth Walker" and "Kenneth Walker III" collide (#103). They score NamesakeBase
    // instead of the ranker score, whose activity and name-prefix context would outweigh the
    // metadata ESPN supplies; the ranker score only breaks exact ties. Invariants, pinned by
    // SleeperPlayerResolverTests:
    // - ExactNameBoost < min(TeamMatchBoost, PositionMatchBoost): any matching team or position
    //   beats suffix-exactness, which only decides between otherwise-equal namesakes.
    // - TeamMatchBoost + PositionMatchBoost < MatchConfidencePolicy.MinMargin <= that sum plus
    //   ExactNameBoost: namesakes separated by metadata alone stay Low (#21); a suffix-exact name
    //   backed by both team and position is confident.
    // - Activity does not outrank a position match (#120): ESPN's position is explicit metadata,
    //   while activity is inferred from team and only breaks exact ties. A position-label mismatch
    //   can therefore pick an inactive namesake, but only as Low, so it is shown and not learned.
    // NamesakeBase exceeds any non-namesake score (FuzzyPlayerSearchRanker.MaxScore plus every
    // boost below).
    internal const int NamesakeBase = 200;
    internal const int ExactNameBoost = 5;
    internal const int TeamMatchBoost = 8;
    internal const int PositionMatchBoost = 7;
    internal const int DstDefBoost = 25;
    internal const int DstTeamBoost = 12;

    public async Task<PlayerDto?> ResolveByInternalId(
        string playerId,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(playerId))
        {
            return null;
        }

        var snapshot = await catalog.GetSnapshotAsync(ct).ConfigureAwait(false);
        if (snapshot.Count == 0)
        {
            // Cold/empty snapshot: "not ready", not "id unknown". Without this guard every id
            // resolves null and the mapper mistakes it for a stale mapping, running fallback that
            // can learn a bad entry (#21). Same defensive early-out as ResolveByNameAndMeta.
            logger.LogDebug(
                "ResolveByInternalId('{PlayerId}') on empty snapshot — catalog not ready",
                playerId
            );
            return null;
        }

        return snapshot.TryGet(playerId, out var lite)
            ? new PlayerDto(lite.PlayerId, lite.FullName, lite.Position, lite.NflTeam)
            : null;
    }

    public async Task<NameMatch?> ResolveByNameAndMeta(
        string fullName,
        string? position = null,
        string? nflTeam = null,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return null;
        }

        var snapshot = await catalog.GetSnapshotAsync(ct).ConfigureAwait(false);
        if (snapshot.Count == 0)
        {
            return null;
        }

        // Normalize ESPN inputs
        string cleanedName = StripSuffixes(fullName);
        string desiredTeam = string.IsNullOrWhiteSpace(nflTeam) ? "" : nflTeam.ToUpperInvariant();
        bool isDstQuery = IsDstOrDef(position);

        var dstMatch = TryResolveDstFastPath(snapshot, position, nflTeam);
        if (dstMatch is not null)
        {
            return dstMatch;
        }

        var query = new NameQuery(
            cleanedName,
            WithoutDots(fullName.Trim()),
            position,
            desiredTeam,
            isDstQuery
        );
        var scored = ScoreCandidates(snapshot.All, query);
        if (scored.Count == 0)
        {
            return null;
        }

        var (best, runnerUpScore) = PickBest(scored);

        if (best.Score < MinAcceptScore)
        {
            var retry = RetryWithLastName(snapshot, query, best.Score);
            if (retry is not null)
            {
                (best, runnerUpScore) = retry.Value;
            }
        }

        if (best.Score < MinAcceptScore)
        {
            return null;
        }

        return new NameMatch(
            new PlayerDto(best.P.PlayerId, best.P.FullName, best.P.Position, best.P.NflTeam),
            MatchConfidencePolicy.Evaluate(best.Score, runnerUpScore)
        );
    }

    private static bool IsDstOrDef(string? position) =>
        !string.IsNullOrWhiteSpace(position)
        && (
            position.Equals("DST", StringComparison.OrdinalIgnoreCase)
            || position.Equals("DEF", StringComparison.OrdinalIgnoreCase)
        );

    /// <summary>
    /// Sleeper stores defenses by team code; ESPN sends DST/DEF with a team code. When both are
    /// present, resolve deterministically by team code instead of falling through to name scoring.
    /// </summary>
    private static NameMatch? TryResolveDstFastPath(
        PlayersSnapshot snapshot,
        string? position,
        string? nflTeam
    )
    {
        if (!IsDstOrDef(position) || string.IsNullOrWhiteSpace(nflTeam))
        {
            return null;
        }

        var code = nflTeam.ToUpperInvariant();

        // 1) exact by player_id == team code (how Sleeper stores DEF)
        if (
            snapshot.TryGet(code, out var defById)
            && string.Equals(defById.Position, "DEF", StringComparison.OrdinalIgnoreCase)
        )
        {
            // Deterministic team-code lookup — unambiguous, safe to learn.
            return new NameMatch(
                new PlayerDto(
                    defById.PlayerId,
                    defById.FullName,
                    defById.Position,
                    defById.NflTeam
                ),
                MatchConfidence.High
            );
        }

        // 2) fallback: search by (Position=DEF && NflTeam==code)
        var def = snapshot.All.FirstOrDefault(p =>
            string.Equals(p.Position, "DEF", StringComparison.OrdinalIgnoreCase)
            && string.Equals(p.NflTeam, code, StringComparison.OrdinalIgnoreCase)
        );

        if (def is null)
        {
            return null;
        }

        // Matched by (Position=DEF, NflTeam=code) — unambiguous, safe to learn.
        return new NameMatch(
            new PlayerDto(def.PlayerId, def.FullName, def.Position, def.NflTeam),
            MatchConfidence.High
        );
    }

    /// <summary>
    /// Scores every candidate against the query name: namesakes on <see cref="NamesakeBase"/>,
    /// others on the ranker score, then boosts for team/position matches and DST/DEF
    /// cross-mapping. Used for both the primary query and the last-name-only retry.
    /// </summary>
    private List<Scored> ScoreCandidates(IEnumerable<PlayerLite> candidates, NameQuery query)
    {
        var scored = new List<Scored>();

        foreach (var p in candidates)
        {
            var rankerScore = ranker.Score(
                query.Name,
                p.FullName,
                p.Position ?? "UNK",
                p.NflTeam ?? string.Empty
            );
            if (rankerScore == int.MinValue)
            {
                continue;
            }

            var baseScore = BaseScore(p, query, rankerScore);
            scored.Add(new Scored(p, baseScore + ScoreBoost(p, query), rankerScore));
        }

        return scored;
    }

    /// <summary>
    /// Name score before boosts: the namesake score when <paramref name="p"/> is a namesake
    /// of the query, otherwise the ranker score.
    /// </summary>
    private static int BaseScore(PlayerLite p, NameQuery query, int rankerScore) =>
        NamesakeScore(p, query) ?? rankerScore;

    private static int ScoreBoost(PlayerLite p, NameQuery query)
    {
        var (_, _, position, desiredTeam, isDstQuery) = query;
        int boost = 0;

        // prefer team match if provided
        if (MatchesTeam(p, desiredTeam))
        {
            boost += TeamMatchBoost;
        }

        // prefer same position
        if (
            !string.IsNullOrWhiteSpace(position)
            && string.Equals(p.Position, position, StringComparison.OrdinalIgnoreCase)
        )
        {
            boost += PositionMatchBoost;
        }

        // DST/DEF handling: if query is DST/DEF, prefer DEF strongly and require team to mean more.
        // Sleeper uses DEF; ESPN sends DST. Reward DEF when searching DST.
        if (isDstQuery && string.Equals(p.Position, "DEF", StringComparison.OrdinalIgnoreCase))
        {
            boost += DstDefBoost;

            // If we also have team, give another nudge so the correct city/franchise wins
            if (MatchesTeam(p, desiredTeam))
            {
                boost += DstTeamBoost;
            }
        }

        return boost;
    }

    /// <summary>
    /// Name score for a namesake of the query, or null when <paramref name="p"/> is not one.
    /// A suffix-exact namesake (same written suffix, ignoring dots) gets <see cref="ExactNameBoost"/>.
    /// </summary>
    private static int? NamesakeScore(PlayerLite p, NameQuery query)
    {
        // Cheap prefix gate first: suffix stripping allocates, and this runs per candidate.
        if (
            string.IsNullOrEmpty(p.FullName)
            || !p.FullName.StartsWith(query.Name, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(
                StripSuffixes(p.FullName),
                query.Name,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return null;
        }

        return string.Equals(
            WithoutDots(p.FullName),
            query.ExactKey,
            StringComparison.OrdinalIgnoreCase
        )
            ? NamesakeBase + ExactNameBoost
            : NamesakeBase;
    }

    private static string WithoutDots(string name) =>
        name.Replace(".", string.Empty, StringComparison.Ordinal);

    private static bool MatchesTeam(PlayerLite p, string desiredTeam) =>
        !string.IsNullOrWhiteSpace(desiredTeam)
        && string.Equals(
            p.NflTeam?.ToUpperInvariant(),
            desiredTeam,
            StringComparison.OrdinalIgnoreCase
        );

    /// <summary>
    /// Picks the highest-scoring candidate. Also returns the runner-up score so the confidence
    /// policy can tell a unique match from an ambiguous same-name pair.
    /// </summary>
    private static (Scored Best, int RunnerUpScore) PickBest(List<Scored> scored)
    {
        var ordered = scored
            .OrderByDescending(s => s.Score)
            .ThenByDescending(s => s.RankerScore)
            .ThenBy(s => s.P.FullName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        int runnerUpScore = ordered.Count > 1 ? ordered[1].Score : int.MinValue;
        return (ordered[0], runnerUpScore);
    }

    /// <summary>
    /// Last-name-only retry often fixes suffix mismatches (Jr./III). Only adopted if it scores
    /// higher than the original best match.
    /// </summary>
    private (Scored Best, int RunnerUpScore)? RetryWithLastName(
        PlayersSnapshot snapshot,
        NameQuery query,
        int currentBestScore
    )
    {
        var last = ranker.ExtractLastName(query.Name);
        if (
            string.IsNullOrWhiteSpace(last)
            || last.Equals(query.Name, StringComparison.OrdinalIgnoreCase)
        )
        {
            return null;
        }

        var scoredLast = ScoreCandidates(snapshot.All, query with { Name = last });
        if (scoredLast.Count == 0)
        {
            return null;
        }

        var result = PickBest(scoredLast);
        return result.Best.Score > currentBestScore ? result : null;
    }

    private static string StripSuffixes(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        // Remove common suffix tokens (with or without dot)
        // e.g., "Travis Etienne Jr." -> "Travis Etienne"
        var tokens = name.Split(
                ' ',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            )
            .ToList();
        if (tokens.Count == 0)
        {
            return string.Empty;
        }

        static bool IsSuffix(string s)
        {
            s = s.Trim().TrimEnd('.');
            return s.Equals("Jr", StringComparison.OrdinalIgnoreCase)
                || s.Equals("Sr", StringComparison.OrdinalIgnoreCase)
                || s.Equals("II", StringComparison.OrdinalIgnoreCase)
                || s.Equals("III", StringComparison.OrdinalIgnoreCase)
                || s.Equals("IV", StringComparison.OrdinalIgnoreCase)
                || s.Equals("V", StringComparison.OrdinalIgnoreCase);
        }

        // Drop trailing suffix tokens (can be multiple)
        while (tokens.Count > 0 && IsSuffix(tokens[^1]))
        {
            tokens.RemoveAt(tokens.Count - 1);
        }

        return string.Join(' ', tokens);
    }

    /// <param name="Name">Suffix-stripped query name scored against candidates.</param>
    /// <param name="ExactKey">The ESPN name as given, minus dots, for the suffix-exact boost.</param>
    /// <param name="Position">The ESPN position, or null when unknown.</param>
    /// <param name="DesiredTeam">The ESPN team the candidate should be on.</param>
    /// <param name="IsDstQuery">Whether the query names a team defence rather than a person.</param>
    private sealed record NameQuery(
        string Name,
        string ExactKey,
        string? Position,
        string DesiredTeam,
        bool IsDstQuery
    );

    /// <param name="P">The scored candidate.</param>
    /// <param name="Score">The resolver's own score for the candidate.</param>
    /// <param name="RankerScore">The fuzzy ranker's score, kept to break exact score ties.</param>
    private readonly record struct Scored(PlayerLite P, int Score, int RankerScore);
}
