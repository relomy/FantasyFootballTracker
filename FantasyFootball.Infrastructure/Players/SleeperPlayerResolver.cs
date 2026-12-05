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

    // Name-equality boosts. Suffixes (Jr./III) are ignored on both sides, so "Kenneth Walker" and
    // "Kenneth Walker III" are one same-name collision for position/team to break (#103). A
    // smaller extra boost rewards a suffix-exact match without letting it override position/team.
    private const int SameNameBoost = 100;
    private const int ExactNameBoost = 15;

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

        var query = new NameQuery(cleanedName, fullName.Trim(), position, desiredTeam, isDstQuery);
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
    /// Scores every candidate against <paramref name="queryName"/>, boosting for team/position
    /// matches, DST/DEF cross-mapping, and exact-name equality. Used for both the primary query
    /// and the last-name-only retry.
    /// </summary>
    private List<(PlayerLite P, int Score)> ScoreCandidates(
        IEnumerable<PlayerLite> candidates,
        NameQuery query
    )
    {
        var scored = new List<(PlayerLite P, int Score)>();

        foreach (var p in candidates)
        {
            var baseScore = ranker.Score(
                query.Name,
                p.FullName,
                p.Position ?? "UNK",
                p.NflTeam ?? string.Empty
            );
            if (baseScore == int.MinValue)
            {
                continue;
            }

            scored.Add((p, baseScore + ScoreBoost(p, query)));
        }

        return scored;
    }

    private static int ScoreBoost(PlayerLite p, NameQuery query)
    {
        var (_, _, position, desiredTeam, isDstQuery) = query;
        int boost = 0;

        // prefer team match if provided
        if (MatchesTeam(p, desiredTeam))
        {
            boost += 8;
        }

        // prefer same position
        if (
            !string.IsNullOrWhiteSpace(position)
            && string.Equals(p.Position, position, StringComparison.OrdinalIgnoreCase)
        )
        {
            boost += 6;
        }

        // DST/DEF handling: if query is DST/DEF, prefer DEF strongly and require team to mean more.
        // Sleeper uses DEF; ESPN sends DST. Reward DEF when searching DST.
        if (isDstQuery && string.Equals(p.Position, "DEF", StringComparison.OrdinalIgnoreCase))
        {
            boost += 25;

            // If we also have team, give another nudge so the correct city/franchise wins
            if (MatchesTeam(p, desiredTeam))
            {
                boost += 12;
            }
        }

        return boost + NameBoost(p, query);
    }

    private static int NameBoost(PlayerLite p, NameQuery query)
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
            return 0;
        }

        return string.Equals(p.FullName, query.RawName, StringComparison.OrdinalIgnoreCase)
            ? SameNameBoost + ExactNameBoost
            : SameNameBoost;
    }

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
    private static ((PlayerLite P, int Score) Best, int RunnerUpScore) PickBest(
        List<(PlayerLite P, int Score)> scored
    )
    {
        var ordered = scored
            .OrderByDescending(s => s.Score)
            .ThenBy(s => s.P.FullName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        int runnerUpScore = ordered.Count > 1 ? ordered[1].Score : int.MinValue;
        return (ordered[0], runnerUpScore);
    }

    /// <summary>
    /// Last-name-only retry often fixes suffix mismatches (Jr./III). Only adopted if it scores
    /// higher than the original best match.
    /// </summary>
    private ((PlayerLite P, int Score) Best, int RunnerUpScore)? RetryWithLastName(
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
    /// <param name="RawName">The ESPN name as given, for the suffix-exact boost.</param>
    private sealed record NameQuery(
        string Name,
        string RawName,
        string? Position,
        string DesiredTeam,
        bool IsDstQuery
    );
}
