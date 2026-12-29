using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Infrastructure.Tests;

// The ESPN waiver list (GetWaiversAsync): status, acting team and owner, players and the bid.
public sealed partial class EspnProviderTests
{
    private static readonly EspnTeamStub[] WaiverTeams =
    [
        new()
        {
            Id = 1,
            Abbrev = "ALP",
            Name = "Alpine Narwhals",
            Owners = ["{OWN-1}"],
        },
        new()
        {
            Id = 2,
            Abbrev = "BRV",
            Name = "Bravado Puffins",
            Owners = ["{OWN-2}"],
        },
    ];

    private static readonly EspnMember[] WaiverMembers =
    [
        new()
        {
            Id = "{own-1}",
            FirstName = "Ann",
            LastName = "Lee",
            DisplayName = "annlee",
        },
        new() { Id = "{OWN-2}", DisplayName = "bobby" },
    ];

    private static Task<IReadOnlyList<WaiverEntryDto>> ReadWaivers(
        params EspnTransaction[] period5
    ) =>
        CreateProvider(
                client: new FakeEspnClient(
                    transactionsByPeriod: new Dictionary<int, List<EspnTransaction>>
                    {
                        [5] = [.. period5],
                    },
                    teams: WaiverTeams
                )
                {
                    Members = WaiverMembers,
                },
                mapper: ActivityMapper()
            )
            .GetWaiversAsync("12345", week: 5);

    [Theory]
    [InlineData("EXECUTED", "claimed")]
    [InlineData("executed", "claimed")]
    [InlineData("FAILED_INVALIDPLAYERS", "failed")]
    [InlineData("FAILED_ROSTERLIMIT", "failed")]
    [InlineData("PENDING", "pending")]
    [InlineData("SOMETHING_NEW", "pending")]
    public async Task GetWaivers_Maps_Status(string espn, string expected)
    {
        var waivers = await ReadWaivers(Txn("a", "WAIVER", espn, 1, null, null, Item("ADD", 111)));

        Assert.Equal(expected, Assert.Single(waivers).Status);
    }

    [Fact]
    public async Task GetWaivers_Keeps_Cancelled_As_Pending()
    {
        var waivers = await ReadWaivers(
            Txn("a", "WAIVER", "CANCELED", 1, null, null, Item("ADD", 111))
        );

        Assert.Equal("pending", Assert.Single(waivers).Status);
    }

    [Fact]
    public async Task GetWaivers_Names_Team_And_Owner()
    {
        var waivers = await ReadWaivers(
            Txn("a", "WAIVER", "EXECUTED", 1, null, null, Item("ADD", 111)),
            Txn("b", "FREEAGENT", "EXECUTED", 2, null, null, Item("ADD", 222)),
            Txn("c", "WAIVER", "EXECUTED", 9, null, null, Item("ADD", 333))
        );

        Assert.Equal("t1", waivers[0].AddedByTeamId);
        Assert.Equal("Alpine Narwhals", waivers[0].AddedByTeamName);
        Assert.Equal("{OWN-1}", waivers[0].AddedByOwnerId);
        Assert.Equal("Ann Lee", waivers[0].AddedByOwnerName);
        // No last name: the member's display name stands in.
        Assert.Equal("t2", waivers[1].AddedByTeamId);
        Assert.Equal("bobby", waivers[1].AddedByOwnerName);
        // A team the league website does not list keeps its id only.
        Assert.Equal("t9", waivers[2].AddedByTeamId);
        Assert.Null(waivers[2].AddedByTeamName);
        Assert.Null(waivers[2].AddedByOwnerId);
        Assert.Null(waivers[2].AddedByOwnerName);
    }

    [Fact]
    public async Task GetWaivers_Maps_Added_And_Dropped_Players()
    {
        var waivers = await ReadWaivers(
            Txn("a", "WAIVER", "EXECUTED", 1, null, null, Item("ADD", 111), Item("DROP", 222)),
            Txn("b", "FREEAGENT", "EXECUTED", 1, null, null, Item("DROP", 333)),
            Txn("c", "FREEAGENT", "EXECUTED", 1, null, null, Item("ADD", 999))
        );

        Assert.Equal("pA", waivers[0].PlayerAdded?.PlayerId);
        Assert.Equal("pB", waivers[0].PlayerDropped?.PlayerId);
        Assert.Null(waivers[1].PlayerAdded);
        Assert.Equal("pC", waivers[1].PlayerDropped?.PlayerId);
        // An id the mapper cannot place is no player, not a failure.
        Assert.Null(waivers[2].PlayerAdded);
    }

    [Fact]
    public async Task GetWaivers_Leaves_Out_Other_Transaction_Types()
    {
        var waivers = await ReadWaivers(
            Txn("a", "ROSTER", "EXECUTED", 1, null, null, Item("DROP", 111)),
            Txn("b", "TRADE_ACCEPT", "EXECUTED", 1, null, null, Item("TRADE", 222, 1, 2)),
            Txn("c", "waiver", "EXECUTED", 1, null, null, Item("ADD", 333))
        );

        Assert.Equal("pC", Assert.Single(waivers).PlayerAdded?.PlayerId);
    }

    [Fact]
    public async Task GetWaivers_Carries_The_Bid()
    {
        var bid = Txn("a", "WAIVER", "EXECUTED", 1, null, null, Item("ADD", 111));
        bid.BidAmount = 12;
        var free = Txn("b", "FREEAGENT", "EXECUTED", 1, null, null, Item("ADD", 222));

        var waivers = await ReadWaivers(bid, free);

        Assert.Equal(12m, waivers[0].BidAmount);
        Assert.Null(waivers[1].BidAmount);
    }

    [Fact]
    public async Task GetWaivers_Without_Week_Drops_Repeated_Transaction_Ids()
    {
        var client = new FakeEspnClient(
            status: new EspnStatus { FirstScoringPeriod = 1, FinalScoringPeriod = 2 },
            transactionsByPeriod: new Dictionary<int, List<EspnTransaction>>
            {
                [1] = [Txn("a", "WAIVER", "EXECUTED", 1, null, null, Item("ADD", 111))],
                [2] = [Txn("a", "WAIVER", "EXECUTED", 1, null, null, Item("ADD", 111))],
            }
        );

        var waivers = await CreateProvider(client: client, mapper: ActivityMapper())
            .GetWaiversAsync("12345");

        Assert.Single(waivers);
    }

    [Fact]
    public async Task GetWaivers_Throws_When_The_Read_Fails()
    {
        var client = new FakeEspnClient(transactionsFailure: new HttpRequestException("down"));

        await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            CreateProvider(client: client).GetWaiversAsync("12345", week: 5)
        );
    }

    [Fact]
    public async Task GetWaivers_ReturnsEmptyList()
    {
        var p = CreateProvider();

        var waivers = await p.GetWaiversAsync("12345", ct: CancellationToken.None);

        Assert.NotNull(waivers);
        Assert.Empty(waivers);
    }

    [Fact]
    public async Task GetWaivers_WithWeekFilter_PassesWeekAsScoringPeriodId_NoRemapping()
    {
        var client = new FakeEspnClient(
            transactionsByPeriod: new Dictionary<int, List<EspnTransaction>>
            {
                [5] = new List<EspnTransaction>
                {
                    new EspnTransaction
                    {
                        Id = "t1",
                        Type = "WAIVER",
                        Status = "EXECUTED",
                    },
                },
            }
        );
        var p = CreateProvider(client: client);

        var waivers = await p.GetWaiversAsync("12345", week: 5, ct: CancellationToken.None);

        // Exactly one call, scoped to scoringPeriodId=5 (the caller's raw week value, unmapped).
        Assert.Equal(new List<int?> { 5 }, client.RequestedScoringPeriods);
        Assert.Single(waivers);
        Assert.Equal("claimed", waivers[0].Status);
    }

    [Fact]
    public async Task GetWaivers_WithWeekZero_ReturnsEmptyList_EspnHasNoScoringPeriodZero()
    {
        // ESPN has no scoringPeriodId=0 concept; the request still passes through as-is
        // and the (empty, since nothing is stubbed for period 0) response is a valid 200.
        var client = new FakeEspnClient();
        var p = CreateProvider(client: client);

        var waivers = await p.GetWaiversAsync("12345", week: 0, ct: CancellationToken.None);

        Assert.Equal(new List<int?> { 0 }, client.RequestedScoringPeriods);
        Assert.Empty(waivers);
    }

    [Fact]
    public async Task GetWaivers_WithoutWeekFilter_LoopsAcrossFullSeasonScoringPeriods()
    {
        var client = new FakeEspnClient(
            status: new EspnStatus { FirstScoringPeriod = 1, FinalScoringPeriod = 3 },
            transactionsByPeriod: new Dictionary<int, List<EspnTransaction>>
            {
                [1] = new List<EspnTransaction>
                {
                    new EspnTransaction
                    {
                        Id = "t1",
                        Type = "WAIVER",
                        Status = "EXECUTED",
                    },
                },
                [2] = new List<EspnTransaction>(), // no activity that period
                [3] = new List<EspnTransaction>
                {
                    new EspnTransaction
                    {
                        Id = "t3",
                        Type = "FREEAGENT",
                        Status = "EXECUTED",
                    },
                },
            }
        );
        var p = CreateProvider(client: client);

        var waivers = await p.GetWaiversAsync("12345", ct: CancellationToken.None);

        // No scoringPeriodId (null) request: full season loop across every period instead.
        Assert.Equal(new List<int?> { 1, 2, 3 }, client.RequestedScoringPeriods);
        Assert.Equal(2, waivers.Count);
    }
}
