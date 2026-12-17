using FantasyFootball.Application.Dtos;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Application.Players;

/// <summary>Why a roster player's injury status could not be determined (GLOSSARY.md "Injury status").</summary>
public enum InjuryReason
{
    ReadFailed,
}

/// <summary>
/// The one enrichment step that attaches injury status to an assembled roster. Each player is
/// looked up in the players catalog by canonical internal player id, so ESPN players get it
/// through the crosswalk; a player missing from the catalog is known with no status. Providers
/// never set it. Injury status only decorates the roster: if the catalog cannot be read the roster
/// still answers, with every player's status unknown (read failed), since the roster fetch alone
/// decides whether a roster fails (docs/adr/0004). Cancellation still propagates.
/// </summary>
public static partial class RosterInjuries
{
    public static async Task<RosterDto> AttachAsync(
        RosterDto roster,
        IPlayersCatalog catalog,
        ILogger logger,
        CancellationToken ct
    )
    {
        var snapshot = await ReadAsync(catalog, logger, ct);
        return snapshot is null ? MarkUnreadable(roster) : Attach(roster, snapshot);
    }

    private static async Task<PlayersSnapshot?> ReadAsync(
        IPlayersCatalog catalog,
        ILogger logger,
        CancellationToken ct
    )
    {
        try
        {
            return await catalog.GetSnapshotAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogCatalogUnavailable(logger, ex);
            return null;
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Injury catalog unavailable; roster injury status is unknown."
    )]
    private static partial void LogCatalogUnavailable(ILogger logger, Exception ex);

    private static RosterDto MarkUnreadable(RosterDto roster) =>
        roster.MapPlayers(p =>
            p with
            {
                InjuryStatus = Checked<string?, InjuryReason>.Unknown(InjuryReason.ReadFailed),
            }
        );

    private static RosterDto Attach(RosterDto roster, PlayersSnapshot catalog) =>
        roster.MapPlayers(p => Attach(p, catalog));

    private static PlayerDto Attach(PlayerDto player, PlayersSnapshot catalog) =>
        player with
        {
            InjuryStatus = Checked<string?, InjuryReason>.Of(
                catalog.TryGetDetail(player.PlayerId, out var detail) ? detail.InjuryStatus : null
            ),
        };
}
