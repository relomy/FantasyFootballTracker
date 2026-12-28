using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Tests.Http;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests;

public sealed class EspnApiClientTests : IDisposable
{
    private const string League = "apis/v3/games/ffl/seasons/2025/segments/0/leagues/123";
    private readonly StubHttpMessageHandler _stub = new();
    private readonly HttpClient _http;
    private readonly EspnApiClient _client;

    public EspnApiClientTests()
    {
        _http = new HttpClient(_stub, disposeHandler: false)
        {
            BaseAddress = new Uri("https://lm-api-reads.fantasy.espn.com/"),
        };
        _client = new EspnApiClient(new FakeFactory(_http));
    }

    public void Dispose()
    {
        _http.Dispose();
        _stub.Dispose();
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "teams": null }""")]
    [InlineData("""{ "teams": {} }""")]
    public async Task GetRostersAsync_Throws_When_Teams_Array_Is_Missing_Or_Malformed(string json)
    {
        // A payload without a teams array is not a league with no teams (docs/adr/0004).
        _stub.AddJson($"{League}?view=mRoster&view=mTeam", json);

        await Assert.ThrowsAsync<JsonException>(() =>
            _client.GetRostersAsync(2025, "123", EspnLeagueView.Empty, CancellationToken.None)
        );
    }

    [Fact]
    public async Task GetRostersAsync_Reads_LineupSlotId_Per_Entry_And_Leaves_It_Null_When_Absent()
    {
        _stub.AddJson(
            $"{League}?view=mRoster&view=mTeam",
            """
            { "teams": [ { "id": 1, "roster": { "entries": [
              { "lineupSlotId": 20, "playerPoolEntry": { "player": { "id": 111, "fullName": "Player One" } } },
              { "playerPoolEntry": { "player": { "id": 222, "fullName": "Player Two" } } }
            ] } } ] }
            """
        );

        var teams = await _client.GetRostersAsync(
            2025,
            "123",
            EspnLeagueView.Empty,
            CancellationToken.None
        );

        Assert.Equal([20, null], teams[0].Players.Select(p => p.LineupSlotId));
    }

    [Fact]
    public async Task GetRostersAsync_Reads_Overall_Standings_From_The_Combined_Roster_Response()
    {
        // The website read answers with different standings; only the roster response counts.
        _stub.AddJson(
            $"{League}?view=mSettings&view=mTeam&view=mTeamOwners",
            """{ "teams": [ { "id": 1, "abbrev": "ONE", "record": { "overall": { "wins": 1, "losses": 1, "ties": 0, "pointsFor": 5 } } } ] }"""
        );
        _stub.AddJson(
            $"{League}?view=mRoster&view=mTeam",
            """
            { "teams": [
              { "id": 1, "record": { "overall": { "wins": 7, "losses": 3, "ties": 1, "pointsFor": 1141.5 } },
                "roster": { "entries": [
                  { "lineupSlotId": 20, "playerPoolEntry": { "player": { "id": 111, "fullName": "Player One" } } }
                ] } },
              { "id": 2, "record": { "overall": { "wins": 0, "pointsFor": null } } },
              { "id": 3 }
            ] }
            """
        );

        var teams = await _client.GetRostersAsync(
            2025,
            "123",
            EspnLeagueView.Empty,
            CancellationToken.None
        );

        Assert.Equal(
            (7, 3, 1, 1141.5m),
            (teams[0].Wins, teams[0].Losses, teams[0].Ties, teams[0].PointsFor)
        );
        Assert.Equal(["111"], teams[0].Players.Select(p => p.EspnId));
        Assert.Equal(
            (0, null, null, null),
            (teams[1].Wins, teams[1].Losses, teams[1].Ties, teams[1].PointsFor)
        );
        Assert.Equal(
            (null, null, null, null),
            (teams[2].Wins, teams[2].Losses, teams[2].Ties, teams[2].PointsFor)
        );
        Assert.DoesNotContain(_stub.RequestedPaths, r =>
            r.Contains("view=mStandings", StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task GetRostersAsync_Returns_Empty_For_A_League_With_No_Teams()
    {
        _stub.AddJson($"{League}?view=mRoster&view=mTeam", """{ "teams": [] }""");

        var teams = await _client.GetRostersAsync(
            2025,
            "123",
            EspnLeagueView.Empty,
            CancellationToken.None
        );

        Assert.Empty(teams);
    }

    [Fact]
    public async Task GetLeagueWebsiteAsync_Reads_The_Raw_Site_Each_Call_Without_Caching()
    {
        _stub.AddJson(
            $"{League}?view=mSettings&view=mTeam&view=mTeamOwners",
            """{ "settings": { "name": "Demo" }, "teams": [ { "id": 1, "abbrev": "ONE" } ] }"""
        );

        var first = await _client.GetLeagueWebsiteAsync(2025, "123", CancellationToken.None);
        await _client.GetLeagueWebsiteAsync(2025, "123", CancellationToken.None);

        Assert.Equal("Demo", first?.Settings?.Name);
        Assert.Equal("ONE", Assert.Single(first?.Teams ?? []).Abbrev);
        Assert.Equal(2, _stub.RequestedPaths.Count);
    }
}
