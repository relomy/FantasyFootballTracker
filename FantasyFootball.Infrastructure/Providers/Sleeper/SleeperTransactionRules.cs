using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>Rules the waiver list and the Recent activity feed read from a transaction alike.</summary>
internal static class SleeperTransactionRules
{
    /// <summary>
    /// True for a transaction that never happened (failed or cancelled). Both the activity feed
    /// and the waiver list leave these out.
    /// </summary>
    public static bool IsLeftOut(string? status) =>
        string.Equals(status, "failed", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "canceled", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "cancelled", StringComparison.OrdinalIgnoreCase);

    /// <summary>True once Sleeper has processed the transaction; anything else is pending.</summary>
    public static bool IsComplete(string? status) =>
        string.Equals(status, "complete", StringComparison.OrdinalIgnoreCase);

    /// <summary>The FAAB bid on the transaction, else null.</summary>
    public static decimal? BidOf(SleeperTransaction t) =>
        t.settings?.WaiverBid is int bid ? Convert.ToDecimal(bid) : null;

    /// <summary>The catalog's player for <paramref name="playerId"/>, or false when it has none.</summary>
    public static bool TryGetPlayer(string playerId, PlayersSnapshot snapshot, out PlayerDto player)
    {
        if (snapshot.TryGet(playerId, out var p))
        {
            player = new PlayerDto(playerId, p.FullName, p.Position, p.NflTeam);
            return true;
        }

        player = default!;
        return false;
    }
}
