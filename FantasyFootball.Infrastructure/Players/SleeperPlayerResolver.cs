using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Players;
using Microsoft.Extensions.Logging;

public sealed class SleeperPlayerResolver(
    SleeperPlayersCatalog catalog,
    IPlayerSearchRanker ranker,
    ILogger<SleeperPlayerResolver> logger
) : IPlayerResolver
{
    public async Task<PlayerDto?> ResolveByInternalId(string playerId, CancellationToken ct = default)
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
        string desiredTeam = string.IsNullOrWhiteSpace(nflTeam) ? "" : nflTeam!.ToUpperInvariant();
        bool isDstQuery =
            position is not null
            && (
                position.Equals("DST", StringComparison.OrdinalIgnoreCase)
                || position.Equals("DEF", StringComparison.OrdinalIgnoreCase)
            );

        // --- DST/DEF fast-path: map by team code directly ---
        bool IsDstOrDef(string? pos) =>
            !string.IsNullOrWhiteSpace(pos)
            && (
                pos.Equals("DST", StringComparison.OrdinalIgnoreCase)
                || pos.Equals("DEF", StringComparison.OrdinalIgnoreCase)
            );

        if (IsDstOrDef(position) && !string.IsNullOrWhiteSpace(nflTeam))
        {
            var code = nflTeam!.ToUpperInvariant();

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

            if (def is not null)
            {
                // Matched by (Position=DEF, NflTeam=code) — unambiguous, safe to learn.
                return new NameMatch(
                    new PlayerDto(def.PlayerId, def.FullName, def.Position, def.NflTeam),
                    MatchConfidence.High
                );
            }
        }
        // --- end DST/DEF fast-path ---

        // Score candidates
        var scored = new List<(PlayerLite P, int Score)>(Math.Min(snapshot.Count, 4000));

        foreach (var p in snapshot.All)
        {
            // Map DEF penalty away for DST searches by boosting DEF candidates
            var posForBoost = p.Position ?? string.Empty;
            var baseScore = ranker.Score(
                cleanedName,
                p.FullName,
                p.Position ?? "UNK",
                p.NflTeam ?? string.Empty
            );
            if (baseScore == int.MinValue)
            {
                continue;
            }

            int boost = 0;

            // prefer team match if provided
            if (
                !string.IsNullOrWhiteSpace(desiredTeam)
                && string.Equals(
                    p.NflTeam?.ToUpperInvariant(),
                    desiredTeam,
                    StringComparison.OrdinalIgnoreCase
                )
            )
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

            // DST/DEF handling: if query is DST/DEF, prefer DEF strongly and require team to mean more
            if (isDstQuery)
            {
                // Sleeper uses DEF; ESPN sends DST. Reward DEF when searching DST.
                if (string.Equals(posForBoost, "DEF", StringComparison.OrdinalIgnoreCase))
                {
                    boost += 25;
                }

                // If we also have team, give another nudge so the correct city/franchise wins
                if (
                    !string.IsNullOrWhiteSpace(desiredTeam)
                    && string.Equals(
                        p.NflTeam?.ToUpperInvariant(),
                        desiredTeam,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    boost += 12;
                }
            }

            // exact name equality on the cleaned query gets a big bump
            if (string.Equals(p.FullName, cleanedName, StringComparison.OrdinalIgnoreCase))
            {
                boost += 100;
            }

            scored.Add((p, baseScore + boost));
        }

        if (scored.Count == 0)
        {
            return null;
        }

        // Pick the best; if too weak, try a last-name-only retry. Track the runner-up score so the
        // confidence policy can tell a unique match from an ambiguous same-name pair.
        const int MinAcceptScore = 60;
        var ordered = scored
            .OrderByDescending(s => s.Score)
            .ThenBy(s => s.P.FullName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var best = ordered[0];
        int runnerUpScore = ordered.Count > 1 ? ordered[1].Score : int.MinValue;

        if (best.Score < MinAcceptScore)
        {
            // Retry: last-name-only query often fixes suffix mismatches (Jr./III)
            var last = ranker.ExtractLastName(cleanedName);
            if (
                !string.IsNullOrWhiteSpace(last)
                && !last.Equals(cleanedName, StringComparison.OrdinalIgnoreCase)
            )
            {
                var scoredLast = new List<(PlayerLite P, int Score)>(
                    Math.Min(snapshot.Count, 2000)
                );
                foreach (var p in snapshot.All)
                {
                    var baseScore = ranker.Score(
                        last,
                        p.FullName,
                        p.Position ?? "UNK",
                        p.NflTeam ?? string.Empty
                    );
                    if (baseScore == int.MinValue)
                    {
                        continue;
                    }

                    int boost = 0;
                    if (
                        !string.IsNullOrWhiteSpace(desiredTeam)
                        && string.Equals(
                            p.NflTeam?.ToUpperInvariant(),
                            desiredTeam,
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    {
                        boost += 8;
                    }

                    if (
                        !string.IsNullOrWhiteSpace(position)
                        && string.Equals(p.Position, position, StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        boost += 6;
                    }

                    if (
                        isDstQuery
                        && string.Equals(p.Position, "DEF", StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        boost += 25;
                        if (
                            !string.IsNullOrWhiteSpace(desiredTeam)
                            && string.Equals(
                                p.NflTeam?.ToUpperInvariant(),
                                desiredTeam,
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            boost += 12;
                        }
                    }

                    scoredLast.Add((p, baseScore + boost));
                }

                if (scoredLast.Count > 0)
                {
                    var orderedLast = scoredLast
                        .OrderByDescending(s => s.Score)
                        .ThenBy(s => s.P.FullName, StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    var bestLast = orderedLast[0];

                    if (bestLast.Score > best.Score)
                    {
                        best = bestLast;
                        runnerUpScore =
                            orderedLast.Count > 1 ? orderedLast[1].Score : int.MinValue;
                    }
                }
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
}
