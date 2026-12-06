using System.Globalization;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// Turns one Sleeper transaction into one Recent activity entry (GLOSSARY "Activity entry").
/// </summary>
internal static class SleeperActivityMapper
{
    /// <summary>
    /// True for a transaction that never happened (failed or cancelled). Both the activity feed
    /// and the waiver list leave these out.
    /// </summary>
    public static bool IsLeftOut(string? status) =>
        string.Equals(status, "failed", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "canceled", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "cancelled", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The entry for <paramref name="t"/>, or null when it is left out: failed or cancelled, of a
    /// type the feed does not show, without a timestamp, or with no mapped player moves (and no
    /// picks) left. A player missing from the catalog snapshot is an unmapped move and is skipped.
    /// </summary>
    public static ActivityEntryDto? Map(
        SleeperTransaction t,
        IReadOnlyDictionary<int, string> teamNames,
        PlayersSnapshot snapshot
    )
    {
        if (IsLeftOut(t.status) || (t.status_updated ?? t.created) is not long at)
            return null;

        var adds = t.adds ?? [];
        return TypeOf(t.type, adds.Count > 0) is string type
            ? Build(t, at, type, teamNames, snapshot)
            : null;
    }

    private static ActivityEntryDto? Build(
        SleeperTransaction t,
        long at,
        string type,
        IReadOnlyDictionary<int, string> teamNames,
        PlayersSnapshot snapshot
    )
    {
        var isTrade = type == ActivityTypes.Trade;
        var adds = t.adds ?? [];
        var drops = t.drops ?? [];
        var moves = isTrade
            ? TradeMoves(adds, drops, teamNames, snapshot)
            : PlainMoves(adds, drops, teamNames, snapshot);
        var picks = isTrade ? Picks(t.draft_picks) : null;
        if (moves.Count == 0 && picks is null)
            return null;

        return new ActivityEntryDto(
            t.transaction_id ?? $"{t.type}-{at}",
            DateTimeOffset.FromUnixTimeMilliseconds(at),
            type,
            StatusOf(t.status),
            moves,
            BidOf(t, type),
            picks
        );
    }

    private static string StatusOf(string status) =>
        string.Equals(status, "complete", StringComparison.OrdinalIgnoreCase)
            ? ActivityStatuses.Complete
            : ActivityStatuses.Pending;

    private static decimal? BidOf(SleeperTransaction t, string type) =>
        type == ActivityTypes.WaiverClaim && t.settings?.WaiverBid is int bid ? bid : null;

    private static string? TypeOf(string type, bool hasAdds) =>
        type.ToLowerInvariant() switch
        {
            "waiver" => ActivityTypes.WaiverClaim,
            "free_agent" => hasAdds ? ActivityTypes.FreeAgentAdd : ActivityTypes.Drop,
            "trade" => ActivityTypes.Trade,
            "commissioner" => ActivityTypes.Commissioner,
            _ => null,
        };

    private static List<ActivityMoveDto> PlainMoves(
        Dictionary<string, int> adds,
        Dictionary<string, int> drops,
        IReadOnlyDictionary<int, string> teamNames,
        PlayersSnapshot snapshot
    ) =>
        adds.Select(kv => Move(ActivityMoveKinds.Add, kv.Key, kv.Value, null, teamNames, snapshot))
            .Concat(
                drops.Select(kv =>
                    Move(ActivityMoveKinds.Drop, kv.Key, kv.Value, null, teamNames, snapshot)
                )
            )
            .OfType<ActivityMoveDto>()
            .ToList();

    // A trade lists each side's incoming players; the matching drop names the giving team.
    private static List<ActivityMoveDto> TradeMoves(
        Dictionary<string, int> adds,
        Dictionary<string, int> drops,
        IReadOnlyDictionary<int, string> teamNames,
        PlayersSnapshot snapshot
    ) =>
        adds.Select(kv =>
                Move(
                    ActivityMoveKinds.Add,
                    kv.Key,
                    kv.Value,
                    drops.TryGetValue(kv.Key, out var from) ? from : null,
                    teamNames,
                    snapshot
                )
            )
            .OfType<ActivityMoveDto>()
            .ToList();

    private static ActivityMoveDto? Move(
        string kind,
        string playerId,
        int rosterId,
        int? fromRosterId,
        IReadOnlyDictionary<int, string> teamNames,
        PlayersSnapshot snapshot
    )
    {
        if (!snapshot.TryGet(playerId, out var p))
            return null;

        var fromTeamId = fromRosterId is int from ? $"r{from}" : null;
        return new ActivityMoveDto(
            kind,
            new PlayerDto(playerId, p.FullName, p.Position, p.NflTeam),
            $"r{rosterId}",
            TeamName(teamNames, rosterId),
            fromTeamId
        );
    }

    private static string TeamName(IReadOnlyDictionary<int, string> teamNames, int rosterId) =>
        teamNames.TryGetValue(rosterId, out var name) ? name : $"Team {rosterId}";

    private static List<ActivityPickDto>? Picks(List<SleeperDraftPick>? picks)
    {
        var mapped = (picks ?? [])
            .Where(p =>
                p.previous_owner_id is not null
                && p.owner_id is not null
                && int.TryParse(p.season, NumberStyles.None, CultureInfo.InvariantCulture, out _)
            )
            .Select(p => new ActivityPickDto(
                int.Parse(p.season!, CultureInfo.InvariantCulture),
                p.round,
                $"r{p.previous_owner_id}",
                $"r{p.owner_id}"
            ))
            .ToList();
        return mapped.Count == 0 ? null : mapped;
    }
}
