using FantasyFootball.Application.Errors;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Providers.Espn;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Tests;

// EspnTransactions on its own: no EspnProvider is built.
public sealed partial class EspnProviderTests
{
    private static EspnTransactions CreateTransactions(FakeEspnClient client) =>
        new(
            client,
            EspnTestMetadata.Over(client),
            Options.Create(
                new EspnOptions
                {
                    Enabled = true,
                    Season = 2025,
                    EspnS2 = "test_s2",
                    Swid = "{TEST-SWID}",
                }
            ),
            ActivityMapper(),
            new EspnActivityCache(TimeProvider.System),
            NullLogger.Instance
        );

    [Fact]
    public async Task EspnTransactions_Reads_Waivers_Without_A_Provider()
    {
        var client = new FakeEspnClient(
            transactionsByPeriod: new Dictionary<int, List<EspnTransaction>>
            {
                [5] = [Txn("a", "WAIVER", "EXECUTED", 1, null, null, Item("ADD", 111))],
            },
            teams: WaiverTeams
        );

        var waivers = await CreateTransactions(client).GetWaiversAsync("12345", week: 5);

        var entry = Assert.Single(waivers);
        Assert.Equal("claimed", entry.Status);
        Assert.Equal("t1", entry.AddedByTeamId);
        Assert.Equal("Alpine Narwhals", entry.AddedByTeamName);
    }

    [Fact]
    public async Task EspnTransactions_Reads_Activity_Without_A_Provider()
    {
        var client = ActivityClient(
            new()
            {
                [5] =
                [
                    Txn("a", "FREEAGENT", "EXECUTED", 1, 1700000000000, null, Item("ADD", 111)),
                    Txn(
                        "b",
                        "WAIVER",
                        "FAILED_INVALIDPLAYERS",
                        1,
                        1700000000000,
                        null,
                        Item("ADD", 222)
                    ),
                ],
            }
        );

        var feed = await CreateTransactions(client).GetActivityAsync("12345");

        // The failed claim is left out of activity, though the waiver list would show it as failed.
        var entry = Assert.Single(feed);
        Assert.Equal("a", entry.Id);
        Assert.Equal("complete", entry.Status);
    }

    [Fact]
    public async Task EspnTransactions_Throws_When_The_Read_Fails()
    {
        var client = new FakeEspnClient(transactionsFailure: new HttpRequestException("down"));

        await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            CreateTransactions(client).GetWaiversAsync("12345", week: 5)
        );
    }
}
