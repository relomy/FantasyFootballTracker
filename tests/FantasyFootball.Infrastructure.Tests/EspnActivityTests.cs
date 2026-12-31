using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Infrastructure.Tests;

public sealed partial class EspnProviderTests
{
    private static readonly EspnTeamStub[] ActivityTeams =
    [
        new()
        {
            Id = 1,
            Abbrev = "ALP",
            Name = "Alpine Narwhals",
        },
        new()
        {
            Id = 2,
            Abbrev = "BRV",
            Name = "Bravado Puffins",
        },
    ];

    // Scoring period 5 is the current one, so the default window reads periods 5 and 4.
    private static readonly EspnStatus ActivityStatus = new()
    {
        FirstScoringPeriod = 1,
        FinalScoringPeriod = 17,
        LatestScoringPeriod = 5,
    };

    private static FakeMapper ActivityMapper() =>
        new(
            new()
            {
                ["111"] = Hit("pA", "Alice Runner"),
                ["222"] = Hit("pB", "Bob Catcher"),
                ["333"] = Hit("pC", "Cy Passer"),
            }
        );

    private static EspnTransactionItem Item(
        string type,
        long playerId,
        int? from = null,
        int? to = null
    ) =>
        new()
        {
            Type = type,
            PlayerId = playerId,
            FromTeamId = from,
            ToTeamId = to,
        };

    private static EspnTransaction Txn(
        string id,
        string type,
        string status,
        int teamId,
        long? proposed,
        long? processed,
        params EspnTransactionItem[] items
    ) =>
        new()
        {
            Id = id,
            Type = type,
            Status = status,
            TeamId = teamId,
            ProposedDateMs = proposed,
            ProcessDateMs = processed,
            Items = [.. items],
        };

    private static FakeEspnClient ActivityClient(
        Dictionary<int, List<EspnTransaction>>? byPeriod = null,
        Exception? failure = null
    ) =>
        new(
            status: ActivityStatus,
            transactionsByPeriod: byPeriod,
            teams: ActivityTeams,
            transactionsFailure: failure
        );

    private static Task<IReadOnlyList<ActivityEntryDto>> ReadEspnActivity(
        FakeEspnClient client,
        int weeks = 2,
        EspnActivityCache? cache = null
    ) =>
        CreateProvider(client: client, mapper: ActivityMapper(), activityCache: cache)
            .GetActivityAsync("12345", weeks);

    private static Task<IReadOnlyList<ActivityEntryDto>> ReadEspnActivity(
        params EspnTransaction[] period5
    ) => ReadEspnActivity(ActivityClient(new() { [5] = [.. period5] }));

    [Fact]
    public async Task GetActivityAsync_Maps_A_Waiver_Claim_With_Its_Bid_And_Drop()
    {
        var claim = Txn(
            "w1",
            "WAIVER",
            "EXECUTED",
            1,
            1700000000000,
            1700000500000,
            Item("ADD", 111, to: 1),
            Item("DROP", 222, from: 1)
        );
        claim.BidAmount = 17;

        var feed = await ReadEspnActivity(claim);

        var entry = Assert.Single(feed);
        Assert.Equal("w1", entry.Id);
        Assert.Equal("waiverClaim", entry.Type);
        Assert.Equal("complete", entry.Status);
        Assert.Equal(17m, entry.BidAmount);
        Assert.Equal(1700000500000, entry.At.ToUnixTimeMilliseconds());
        Assert.Collection(
            entry.Moves,
            add =>
            {
                Assert.Equal("add", add.Kind);
                Assert.Equal("Alice Runner", add.Player.FullName);
                Assert.Equal("t1", add.TeamId);
                Assert.Equal("Alpine Narwhals", add.TeamName);
            },
            drop =>
            {
                Assert.Equal("drop", drop.Kind);
                Assert.Equal("Bob Catcher", drop.Player.FullName);
                Assert.Equal("t1", drop.TeamId);
            }
        );
    }

    [Fact]
    public async Task GetActivityAsync_Reads_The_Type_And_Status_In_Any_Case()
    {
        var feed = await ReadEspnActivity(
            Txn("w1", "waiver", "executed", 1, 1700000000000, null, Item("ADD", 111, to: 1))
        );

        var entry = Assert.Single(feed);
        Assert.Equal(("waiverClaim", "complete"), (entry.Type, entry.Status));
    }

    [Fact]
    public async Task GetActivityAsync_Maps_A_Free_Agent_Add_With_No_Bid()
    {
        var feed = await ReadEspnActivity(
            Txn("f1", "FREEAGENT", "EXECUTED", 2, 1700000100000, null, Item("ADD", 111, to: 2))
        );

        var entry = Assert.Single(feed);
        Assert.Equal("freeAgentAdd", entry.Type);
        Assert.Equal("complete", entry.Status);
        Assert.Null(entry.BidAmount);
        Assert.Equal("Bravado Puffins", Assert.Single(entry.Moves).TeamName);
    }

    [Fact]
    public async Task GetActivityAsync_Takes_The_Time_From_Proposed_When_Never_Processed()
    {
        var feed = await ReadEspnActivity(
            Txn("f1", "FREEAGENT", "EXECUTED", 2, 1700000100000, null, Item("ADD", 111, to: 2))
        );

        Assert.Equal(1700000100000, Assert.Single(feed).At.ToUnixTimeMilliseconds());
    }

    [Fact]
    public async Task GetActivityAsync_Maps_A_Drop_Only_Roster_Move_To_A_Drop()
    {
        var feed = await ReadEspnActivity(
            Txn("r1", "ROSTER", "EXECUTED", 1, 1700000200000, null, Item("DROP", 222, from: 1))
        );

        var entry = Assert.Single(feed);
        Assert.Equal("drop", entry.Type);
        Assert.Equal("drop", Assert.Single(entry.Moves).Kind);
    }

    [Fact]
    public async Task GetActivityAsync_Maps_A_Free_Agent_Transaction_With_No_Add_To_A_Drop()
    {
        var feed = await ReadEspnActivity(
            Txn("f1", "FREEAGENT", "EXECUTED", 1, 1700000200000, null, Item("DROP", 222, from: 1))
        );

        Assert.Equal("drop", Assert.Single(feed).Type);
    }

    [Fact]
    public async Task GetActivityAsync_Names_A_Team_The_Website_Does_Not_List_By_Its_Id()
    {
        var feed = await ReadEspnActivity(
            Txn("f1", "FREEAGENT", "EXECUTED", 9, 1700000100000, null, Item("ADD", 111, to: 9))
        );

        var move = Assert.Single(Assert.Single(feed).Moves);
        Assert.Equal(("t9", "Team 9"), (move.TeamId, move.TeamName));
    }

    [Fact]
    public async Task GetActivityAsync_Leaves_Out_Lineup_Roster_Moves()
    {
        var feed = await ReadEspnActivity(
            Txn(
                "r1",
                "ROSTER",
                "EXECUTED",
                1,
                1700000200000,
                null,
                Item("LINEUP", 111, from: 1, to: 1)
            )
        );

        Assert.Empty(feed);
    }

    [Theory]
    [InlineData("FAILED_ROSTERLIMIT")]
    [InlineData("FAILED_AUCTIONBUDGETEXCEEDED")]
    [InlineData("CANCELED")]
    [InlineData("CANCELLED")]
    public async Task GetActivityAsync_Leaves_Out_Failed_And_Cancelled_Transactions(string status)
    {
        var feed = await ReadEspnActivity(
            Txn("w1", "WAIVER", status, 1, 1700000000000, null, Item("ADD", 111, to: 1))
        );

        Assert.Empty(feed);
    }

    [Theory]
    [InlineData("PENDING")]
    [InlineData("SOMETHING_NEW")]
    public async Task GetActivityAsync_Marks_An_Unprocessed_Claim_Pending(string status)
    {
        var feed = await ReadEspnActivity(
            Txn("w1", "WAIVER", status, 1, 1700000000000, null, Item("ADD", 111, to: 1))
        );

        Assert.Equal("pending", Assert.Single(feed).Status);
    }

    [Fact]
    public async Task GetActivityAsync_Maps_An_Accepted_Trade_To_Each_Sides_Incoming_Players()
    {
        var feed = await ReadEspnActivity(
            Txn(
                "x1",
                "TRADE_ACCEPT",
                "EXECUTED",
                1,
                1700000300000,
                1700000400000,
                Item("TRADE", 111, from: 1, to: 2),
                Item("TRADE", 222, from: 2, to: 1)
            )
        );

        var entry = Assert.Single(feed);
        Assert.Equal("trade", entry.Type);
        Assert.Equal("complete", entry.Status);
        Assert.Equal(1700000400000, entry.At.ToUnixTimeMilliseconds());
        Assert.Collection(
            entry.Moves,
            a =>
            {
                Assert.Equal(("add", "Alice Runner", "t2", "Bravado Puffins", "t1"), Fields(a));
            },
            b =>
            {
                Assert.Equal(("add", "Bob Catcher", "t1", "Alpine Narwhals", "t2"), Fields(b));
            }
        );
    }

    private static (string, string, string, string, string?) Fields(ActivityMoveDto m) =>
        (m.Kind, m.Player.FullName, m.TeamId, m.TeamName, m.FromTeamId);

    [Theory]
    [InlineData("TRADE_PROPOSAL", "CANCELED")]
    [InlineData("TRADE_PROPOSAL", "PENDING")]
    [InlineData("TRADE_DECLINE", "EXECUTED")]
    [InlineData("TRADE_ACCEPT", "FAILED_ROSTERLIMIT")]
    public async Task GetActivityAsync_Leaves_Out_Trades_That_Were_Not_Accepted(
        string type,
        string status
    )
    {
        var feed = await ReadEspnActivity(
            Txn("x1", type, status, 1, 1700000300000, null, Item("TRADE", 111, from: 1, to: 2))
        );

        Assert.Empty(feed);
    }

    [Fact]
    public async Task GetActivityAsync_Skips_An_Unmapped_Player_But_Keeps_The_Transaction()
    {
        var feed = await ReadEspnActivity(
            Txn(
                "w1",
                "WAIVER",
                "EXECUTED",
                1,
                1700000000000,
                1700000500000,
                Item("ADD", 111, to: 1),
                Item("DROP", 999, from: 1)
            )
        );

        var move = Assert.Single(Assert.Single(feed).Moves);
        Assert.Equal("Alice Runner", move.Player.FullName);
    }

    [Fact]
    public async Task GetActivityAsync_Leaves_Out_A_Transaction_Whose_Players_Are_All_Unmapped()
    {
        var feed = await ReadEspnActivity(
            Txn("w1", "WAIVER", "EXECUTED", 1, 1700000000000, null, Item("ADD", 999, to: 1)),
            Txn(
                "x1",
                "TRADE_ACCEPT",
                "EXECUTED",
                1,
                1700000300000,
                null,
                Item("TRADE", 998, from: 1, to: 2)
            )
        );

        Assert.Empty(feed);
    }

    [Fact]
    public async Task GetActivityAsync_Reads_This_Scoring_Period_And_Last_Newest_First()
    {
        var client = ActivityClient(
            new()
            {
                [5] =
                [
                    Txn(
                        "a",
                        "FREEAGENT",
                        "EXECUTED",
                        1,
                        1700000100000,
                        null,
                        Item("ADD", 111, to: 1)
                    ),
                ],
                [4] =
                [
                    Txn(
                        "b",
                        "FREEAGENT",
                        "EXECUTED",
                        1,
                        1700000900000,
                        null,
                        Item("ADD", 222, to: 1)
                    ),
                ],
            }
        );

        var feed = await ReadEspnActivity(client);

        Assert.Equal(new List<int?> { 5, 4 }, client.RequestedScoringPeriods);
        Assert.Equal(new[] { "b", "a" }, feed.Select(e => e.Id));
    }

    [Fact]
    public async Task GetActivityAsync_Widens_The_Window_To_The_Weeks_Asked_Never_Below_The_First_Period()
    {
        var client = ActivityClient();

        await ReadEspnActivity(client, weeks: 9);

        Assert.Equal(new List<int?> { 5, 4, 3, 2, 1 }, client.RequestedScoringPeriods);
    }

    [Fact]
    public async Task GetActivityAsync_Lists_A_Transaction_Both_Periods_Return_Once()
    {
        var shared = Txn(
            "a",
            "FREEAGENT",
            "EXECUTED",
            1,
            1700000100000,
            null,
            Item("ADD", 111, to: 1)
        );
        var client = ActivityClient(new() { [5] = [shared], [4] = [shared] });

        Assert.Single(await ReadEspnActivity(client));
    }

    [Fact]
    public async Task GetActivityAsync_Throws_Unavailable_Rather_Than_Returning_An_Empty_Feed()
    {
        var cause = new HttpRequestException("ESPN down");
        var client = ActivityClient(failure: cause);

        var ex = await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            ReadEspnActivity(client)
        );

        Assert.Same(cause, ex.InnerException);
    }

    [Fact]
    public async Task GetActivityAsync_Reads_An_Unrequested_Cancellation_As_A_Failure()
    {
        var client = ActivityClient(failure: new TaskCanceledException("HttpClient timeout"));

        await Assert.ThrowsAsync<ProviderUnavailableException>(() => ReadEspnActivity(client));
    }

    [Fact]
    public async Task GetActivityAsync_Propagates_The_Callers_Own_Cancellation()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var client = ActivityClient(failure: new OperationCanceledException(cts.Token));
        var p = CreateProvider(client: client, mapper: ActivityMapper());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            p.GetActivityAsync("12345", 2, cts.Token)
        );
    }

    [Fact]
    public async Task GetActivityAsync_Keeps_A_Feed_Briefly_And_Reads_Again_After()
    {
        var clock = new ManualClockForActivity();
        var cache = new EspnActivityCache(clock);
        var client = ActivityClient();

        await ReadEspnActivity(client, cache: cache);
        await ReadEspnActivity(client, cache: cache);
        Assert.Equal(2, client.RequestedScoringPeriods.Count);

        clock.Now += EspnActivityCache.EntriesFor;
        await ReadEspnActivity(client, cache: cache);
        Assert.Equal(4, client.RequestedScoringPeriods.Count);
    }

    [Fact]
    public async Task GetActivityAsync_Remembers_A_Failed_Read_Briefly_Then_Reads_Again()
    {
        var clock = new ManualClockForActivity();
        var cache = new EspnActivityCache(clock);
        var down = ActivityClient(failure: new HttpRequestException("down"));

        await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            ReadEspnActivity(down, cache: cache)
        );
        var reads = down.RequestedScoringPeriods.Count;
        await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            ReadEspnActivity(down, cache: cache)
        );
        Assert.Equal(reads, down.RequestedScoringPeriods.Count);

        clock.Now += EspnActivityCache.FailureFor;
        Assert.Empty(await ReadEspnActivity(ActivityClient(), cache: cache));
    }

    [Fact]
    public async Task GetActivityAsync_Does_Not_Hand_A_Cancelled_Callers_Cancellation_To_The_Next()
    {
        var cache = new EspnActivityCache(TimeProvider.System);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var cancelled = CreateProvider(
            client: ActivityClient(failure: new OperationCanceledException(cts.Token)),
            mapper: ActivityMapper(),
            activityCache: cache
        );

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            cancelled.GetActivityAsync("12345", 2, cts.Token)
        );
        var feed = await ReadEspnActivity(ActivityClient(), cache: cache);

        Assert.Empty(feed);
    }

    private sealed class ManualClockForActivity : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
