using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Application.Players;

/// <summary>
/// The one enrichment step that attaches injury status to an assembled roster. Each player is
/// looked up in the players catalog by canonical internal player id, so ESPN players get it
/// through the crosswalk; a player missing from the catalog gets null. Providers never set it.
/// Injury status only decorates the roster: if the catalog cannot be read, the roster is returned
/// unchanged, since the roster fetch alone decides whether a roster fails (docs/adr/0004).
/// Cancellation still propagates.
/// </summary>
public static class RosterInjuries
{
    public static async Task<RosterDto> AttachAsync(
        RosterDto roster,
        IPlayersCatalog catalog,
        CancellationToken ct
    )
    {
        PlayersSnapshot snapshot;
        try
        {
            snapshot = await catalog.GetSnapshotAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return roster;
        }

        return Attach(roster, snapshot);
    }

    private static RosterDto Attach(RosterDto roster, PlayersSnapshot catalog) =>
        roster with
        {
            Teams = roster
                .Teams.Select(team =>
                    team with
                    {
                        Players = team.Players.Select(p => Attach(p, catalog)).ToList(),
                    }
                )
                .ToList(),
        };

    private static PlayerDto Attach(PlayerDto player, PlayersSnapshot catalog) =>
        player with
        {
            InjuryStatus = catalog.TryGetDetail(player.PlayerId, out var detail)
                ? detail.InjuryStatus
                : null,
        };
}
