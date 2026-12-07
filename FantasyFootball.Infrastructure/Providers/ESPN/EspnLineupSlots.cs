using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// The one table from ESPN <c>lineupSlotId</c> to <see cref="RosterSlot"/>. Ids follow the
/// community-documented POSITION_MAP (cwendt94/espn-api football/constant.py): 0-19 and 23-24 are
/// lineup positions (QB, TQB, RB, RB/WR, WR, WR/TE, TE, OP, DT, DE, LB, DL, CB, S, DB, DP, D/ST,
/// K, P, HC, FLEX, ER), 20 is bench, 21 is IR. Anything else (22 is blank, 25 is Rookie, unlisted
/// ids, a missing id) is <see cref="RosterSlot.Unknown"/>, never Bench.
/// </summary>
internal static class EspnLineupSlots
{
    private const int FirstLineupSlotId = 0;
    private const int LastLineupSlotId = 19;
    private const int BenchSlotId = 20;
    private const int ReserveSlotId = 21;
    private const int FirstTrailingLineupSlotId = 23; // FLEX
    private const int LastTrailingLineupSlotId = 24; // ER

    public static RosterSlot ToRosterSlot(int? lineupSlotId) =>
        lineupSlotId switch
        {
            BenchSlotId => RosterSlot.Bench,
            ReserveSlotId => RosterSlot.Reserve,
            >= FirstLineupSlotId and <= LastLineupSlotId => RosterSlot.Starter,
            >= FirstTrailingLineupSlotId and <= LastTrailingLineupSlotId => RosterSlot.Starter,
            _ => RosterSlot.Unknown,
        };
}
