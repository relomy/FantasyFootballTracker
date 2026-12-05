using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Application.Players;

/// <summary>
/// The one enrichment step that attaches injury status to an assembled roster. Each player is
/// looked up in the players catalog by canonical internal player id, so ESPN players get it
/// through the crosswalk; a player missing from the catalog gets null. Providers never set it.
/// </summary>
public static class RosterInjuries
{
    public static RosterDto Attach(RosterDto roster, PlayersSnapshot catalog) =>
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
