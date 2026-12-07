using FantasyFootball.Application.Dtos;
using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Infrastructure.Tests;

public sealed class EspnLineupSlotsTests
{
    [Theory]
    [InlineData(0, RosterSlot.Starter)]
    [InlineData(19, RosterSlot.Starter)]
    [InlineData(20, RosterSlot.Bench)]
    [InlineData(21, RosterSlot.Reserve)]
    [InlineData(22, RosterSlot.Unknown)]
    [InlineData(23, RosterSlot.Starter)]
    [InlineData(24, RosterSlot.Starter)]
    [InlineData(25, RosterSlot.Unknown)]
    [InlineData(-1, RosterSlot.Unknown)]
    [InlineData(null, RosterSlot.Unknown)]
    public void ToRosterSlot_Maps_Slot_Id_Boundaries(int? lineupSlotId, RosterSlot expected) =>
        Assert.Equal(expected, EspnLineupSlots.ToRosterSlot(lineupSlotId));
}
