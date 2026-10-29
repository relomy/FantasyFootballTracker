using System.Collections.Concurrent;
using FantasyFootball.Application.Players;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Players;

/// <summary>
/// Search-focused projection + prefix index with adaptive scoring filter.
/// </summary>
internal sealed class SleeperPlayersIndex
{
    // thresholds/tuning in one place for readability and future tweaks
    private static readonly SearchTuning Tuning = new();

    // immutable rows built at snapshot time
    private readonly Row[] _rows;

    // per-prefix cache → sorted/capped arrays of row indexes
    private readonly ConcurrentDictionary<string, int[]> _prefixIndex = new(StringComparer.Ordinal);

    private readonly ILogger _log;

    private sealed record ScoredCandidates(
        PriorityQueue<(PlayerLite Player, int Score, int SearchRank), int> Heap,
        int Count,
        int Dropped
    );

    private sealed record FilteredCandidates(IReadOnlyList<PlayerLite> Players, int Floor);

    internal readonly record struct Row(
        int SearchRank,
        string PlayerId,
        string FullNameNorm,
        string LastNameNorm,
        string Position,
        string Team
    );

    public SleeperPlayersIndex(IEnumerable<Row> rows, ILogger log)
    {
        _rows = rows?.ToArray() ?? Array.Empty<Row>();
        _log = log;
    }

    public IReadOnlyList<PlayerLite> Search(
        string query,
        int limit,
        IPlayerSearchRanker ranker,
        PlayersSnapshot snapshot
    )
    {
        if (_rows.Length == 0)
            return Array.Empty<PlayerLite>();

        var qNorm = ranker.Normalize(query);
        if (string.IsNullOrWhiteSpace(qNorm) || qNorm.Length < Tuning.MinPrefixLen)
            return Array.Empty<PlayerLite>();

        var maxCandidates = Math.Max(limit * 20, Tuning.MaxCandidatesPerSearch);
        var poolSize = Math.Max(limit * Tuning.PoolPerLimitMultiplier, Tuning.PoolMin);
        var wanted = CollectCandidates(qNorm, maxCandidates);
        var scored = ScoreCandidates(query, wanted, ranker, snapshot, poolSize);
        if (scored.Heap.Count == 0)
            return Array.Empty<PlayerLite>();

        var ordered = OrderCandidates(scored.Heap);
        var filtered = FilterCandidates(ordered, qNorm, limit);
        LogSearch(query, limit, wanted.Count, poolSize, scored, ordered, filtered);
        return filtered.Players;
    }

    private HashSet<int> CollectCandidates(string normalizedQuery, int maxCandidates)
    {
        var tokens = normalizedQuery.Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );
        var wanted = new HashSet<int>();
        AddPrefixCandidates(normalizedQuery, maxCandidates, wanted);
        if (tokens.Length > 1)
        {
            AddPrefixCandidates(tokens[0], maxCandidates, wanted);
            AddPrefixCandidates(tokens[^1], maxCandidates, wanted);
        }
        return wanted;
    }

    private void AddPrefixCandidates(string prefix, int maxCandidates, HashSet<int> wanted)
    {
        if (string.IsNullOrWhiteSpace(prefix) || prefix.Length < Tuning.MinPrefixLen)
            return;

        foreach (var idx in GetOrCreatePrefixBucket(prefix))
        {
            if (wanted.Count >= maxCandidates)
                break;
            wanted.Add(idx);
        }
    }

    private ScoredCandidates ScoreCandidates(
        string query,
        IEnumerable<int> candidateIds,
        IPlayerSearchRanker ranker,
        PlayersSnapshot snapshot,
        int poolSize
    )
    {
        var heap = new PriorityQueue<(PlayerLite Player, int Score, int SearchRank), int>();
        var count = 0;
        var dropped = 0;

        foreach (var idx in candidateIds)
        {
            ref readonly var row = ref _rows[idx];
            if (!snapshot.TryGet(row.PlayerId, out var lite))
                continue;

            var score = ranker.Score(query, lite.FullName, lite.Position, lite.NflTeam);
            if (score == int.MinValue)
                continue;

            heap.Enqueue((lite, score, row.SearchRank), score);
            count++;
            if (heap.Count > poolSize)
            {
                heap.Dequeue();
                dropped++;
            }
        }

        return new ScoredCandidates(heap, count, dropped);
    }

    private static List<(PlayerLite P, int Score, int Sr)> OrderCandidates(
        PriorityQueue<(PlayerLite Player, int Score, int SearchRank), int> heap
    )
    {
        var candidates = new List<(PlayerLite P, int Score, int Sr)>(heap.Count);
        while (heap.TryDequeue(out var elem, out var pri))
        {
            candidates.Add((elem.Player, pri, elem.SearchRank));
        }

        var ordered = candidates
            .OrderByDescending(p => p.Score)
            .ThenBy(p => p.Sr) // lower search_rank is more popular
            .ThenByDescending(p =>
                !string.Equals(p.P.NflTeam, "FA", StringComparison.OrdinalIgnoreCase)
            )
            .ThenBy(p => p.P.FullName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return ordered;
    }

    private static FilteredCandidates FilterCandidates(
        List<(PlayerLite P, int Score, int Sr)> ordered,
        string normalizedQuery,
        int limit
    )
    {
        var bestScore = ordered[0].Score;
        var isShort = normalizedQuery.Length < 3;
        var baseline = isShort ? Tuning.HardFloorShort : Tuning.HardFloorNormal;
        var bandTop = isShort ? Tuning.NearBestBandShort : Tuning.NearBestBandNormal;
        var floor = Math.Max(baseline, bestScore - bandTop);

        var players = ordered
            .Where(p => p.Score >= floor)
            .Take(Math.Max(1, limit))
            .Select(p => p.P)
            .ToArray();
        return new FilteredCandidates(players, floor);
    }

    private void LogSearch(
        string query,
        int limit,
        int total,
        int poolSize,
        ScoredCandidates scored,
        List<(PlayerLite P, int Score, int Sr)> ordered,
        FilteredCandidates filtered
    )
    {
        if (_log.IsEnabled(LogLevel.Debug))
        {
            _log.LogDebug(
                "player-search q='{Query}' limit={Limit} cands={Total} pool={Pool} scored={Scored} dropped={Dropped} best={Best} floor={Floor} kept={Kept}",
                query,
                limit,
                total,
                poolSize,
                scored.Count,
                scored.Dropped,
                ordered[0].Score,
                filtered.Floor,
                filtered.Players.Count
            );
        }

        if (_log.IsEnabled(LogLevel.Trace))
        {
            var preview = ordered
                .Take(5)
                .Select(c =>
                    $"{c.P.FullName} [{c.P.Position}/{c.P.NflTeam}] score={c.Score} rank={c.Sr}"
                )
                .ToArray();

            _log.LogTrace(
                "player-search top candidates for '{Query}': {Preview}",
                query,
                string.Join(" | ", preview)
            );
        }
    }

    private int[] GetOrCreatePrefixBucket(string prefix)
    {
        if (_prefixIndex.TryGetValue(prefix, out var cached))
            return cached;

        // build: filter rows by full/last prefix, sort by search_rank, cap
        var list = new List<(int Idx, int Sr)>(256);
        for (int i = 0; i < _rows.Length; i++)
        {
            ref readonly var r = ref _rows[i];
            if (
                r.FullNameNorm.StartsWith(prefix, StringComparison.Ordinal)
                || r.LastNameNorm.StartsWith(prefix, StringComparison.Ordinal)
            )
            {
                list.Add((i, r.SearchRank));
                if (list.Count >= Tuning.PrefixCap * 2)
                    break; // soft stop
            }
        }

        list.Sort((a, b) => a.Sr.CompareTo(b.Sr)); // more popular first
        var result = list.Take(Tuning.PrefixCap).Select(t => t.Idx).ToArray();

        if (_log.IsEnabled(LogLevel.Trace))
        {
            _log.LogTrace(
                "player-search built prefix '{Prefix}': {Found} → {Kept} rows",
                prefix,
                list.Count,
                result.Length
            );
        }

        _prefixIndex[prefix] = result;
        return result;
    }

    /// <summary>
    /// Centralized, self-documenting search thresholds.
    /// </summary>
    private sealed record SearchTuning(
        int MinPrefixLen = 2,
        int PrefixCap = 600,
        int MaxCandidatesPerSearch = 120,
        int PoolPerLimitMultiplier = 6,
        int PoolMin = 48,
        int HardFloorShort = 85,
        int HardFloorNormal = 70,
        int NearBestBandShort = 10,
        int NearBestBandNormal = 15
    );
}
