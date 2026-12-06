using System.Globalization;
using FantasyFootball.Application.Ownership;

namespace FantasyFootball.Infrastructure.Tests;

// GetLineupPositionsAsync: the lineup positions No roster slot is judged on.
public sealed partial class EspnProviderTests
{
    // Slot ids per cwendt94/espn-api POSITION_MAP; OP starts QB/RB/WR/TE per ffmwr's ESPN mapping
    // (see the wiki's 2026-12-05 roster slot evidence). Zero-count slots are not in the lineup.
    [Theory]
    [InlineData("0:1,2:2,4:2,6:1,23:1,16:1,17:0,20:7,21:1", "DEF,QB,RB,TE,WR")]
    [InlineData("7:1,3:1,5:1,17:1,20:6", "K,QB,RB,TE,WR")]
    [InlineData("0:1,10:2,14:2,15:1,18:1,19:1,25:0", "QB")]
    public async Task GetLineupPositions_Decodes_The_Positions_Its_Lineup_Can_Start(
        string slotCounts,
        string expected
    )
    {
        var p = CreateProvider(client: new FakeEspnClient(lineupSlotCounts: Counts(slotCounts)));

        var lineup = await p.GetLineupPositionsAsync("12345", CancellationToken.None);

        Assert.NotNull(lineup);
        Assert.Equal(expected, string.Join(",", lineup.Order(StringComparer.Ordinal)));
    }

    [Fact]
    public async Task GetLineupPositions_A_Position_Started_Only_Through_Flex_Has_A_Slot()
    {
        // No TE slot (6): the only TE-eligible slot is RB/WR/TE flex (23).
        var p = CreateProvider(
            client: new FakeEspnClient(lineupSlotCounts: Counts("0:1,2:2,4:2,23:1,16:1,17:1"))
        );

        var lineup = await p.GetLineupPositionsAsync("12345", CancellationToken.None);

        Assert.NotNull(lineup);
        Assert.Contains("TE", lineup);
        Assert.False(LineupPositions.HasNoSlotFor(lineup, "TE"));
    }

    // 25 ("Rookie") could start any position, so the lineup is unknown rather than guessed. A
    // lineup with every count zero is missing data, not a league that starts nobody.
    [Theory]
    [InlineData("0:1,25:1")]
    [InlineData("0:0,17:0,20:0")]
    public async Task GetLineupPositions_Is_Unknown_For_An_Unknown_Slot_Or_No_Slots(
        string slotCounts
    )
    {
        var p = CreateProvider(client: new FakeEspnClient(lineupSlotCounts: Counts(slotCounts)));

        Assert.Null(await p.GetLineupPositionsAsync("12345", CancellationToken.None));
    }

    [Fact]
    public async Task GetLineupPositions_Is_Unknown_When_Settings_Carry_No_Slot_Counts()
    {
        var p = CreateProvider(client: new FakeEspnClient(lineupSlotCounts: null, website: true));

        Assert.Null(await p.GetLineupPositionsAsync("12345", CancellationToken.None));
    }

    [Fact]
    public async Task GetLeague_Makes_No_Settings_Call()
    {
        // Lineup positions are read on the ownership path only, never per GetLeagueAsync.
        var client = new FakeEspnClient(lineupSlotCounts: Counts("0:1"));
        var p = CreateProvider(client: client);

        await p.GetLeagueAsync("12345", CancellationToken.None);

        Assert.Equal(0, client.WebsiteCalls);
    }

    private static Dictionary<string, int> Counts(string pairs) =>
        pairs
            .Split(',')
            .Select(pair => pair.Split(':'))
            .ToDictionary(kv => kv[0], kv => int.Parse(kv[1], CultureInfo.InvariantCulture));
}
