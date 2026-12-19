using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests;

public sealed class EspnApiClientTests : IDisposable
{
    private const string League = "apis/v3/games/ffl/seasons/2025/segments/0/leagues/123";
    private readonly string _dataDir = Path.Combine(
        Path.GetTempPath(),
        $"espn-client-tests-{Guid.NewGuid():N}"
    );
    private readonly StubHttpMessageHandler _stub = new();
    private readonly HttpClient _http;
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly EspnApiClient _client;

    public EspnApiClientTests()
    {
        _http = new HttpClient(_stub, disposeHandler: false)
        {
            BaseAddress = new Uri("https://lm-api-reads.fantasy.espn.com/"),
        };
        _stub.AddJson($"{League}?view=mSettings&view=mTeam&view=mTeamOwners", "{}");
        _client = new EspnApiClient(new FakeFactory(_http), _cache, new FakePaths(_dataDir));
    }

    public void Dispose()
    {
        _http.Dispose();
        _stub.Dispose();
        _cache.Dispose();
        if (Directory.Exists(_dataDir))
            Directory.Delete(_dataDir, recursive: true);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "teams": null }""")]
    [InlineData("""{ "teams": {} }""")]
    public async Task GetRostersAsync_Throws_When_Teams_Array_Is_Missing_Or_Malformed(string json)
    {
        // A payload without a teams array is not a league with no teams (docs/adr/0004).
        _stub.AddJson($"{League}?view=mRoster", json);

        await Assert.ThrowsAsync<JsonException>(() =>
            _client.GetRostersAsync(2025, "123", CancellationToken.None)
        );
    }

    [Fact]
    public async Task GetRostersAsync_Reads_LineupSlotId_Per_Entry_And_Leaves_It_Null_When_Absent()
    {
        _stub.AddJson(
            $"{League}?view=mRoster",
            """
            { "teams": [ { "id": 1, "roster": { "entries": [
              { "lineupSlotId": 20, "playerPoolEntry": { "player": { "id": 111, "fullName": "Player One" } } },
              { "playerPoolEntry": { "player": { "id": 222, "fullName": "Player Two" } } }
            ] } } ] }
            """
        );

        var teams = await _client.GetRostersAsync(2025, "123", CancellationToken.None);

        Assert.Equal([20, null], teams[0].Players.Select(p => p.LineupSlotId));
    }

    // Fixtures/espn-mmatchup.json: a real ?view=mMatchup capture (periods 14 and 15), keeping the
    // status and schedule; per-team roster blobs and stat maps were dropped, the mapper never reads
    // them. Period 15 has two byes (teams 9 and 8: a home side with no away key).
    [Fact]
    public async Task GetScheduleAsync_Reads_The_Period_And_Each_Pairing_Including_A_Bye()
    {
        _stub.AddJson(
            $"{League}?view=mMatchup",
            await File.ReadAllTextAsync(
                Path.Combine(AppContext.BaseDirectory, "Fixtures", "espn-mmatchup.json")
            )
        );

        var schedule = await _client.GetScheduleAsync(2025, "123", CancellationToken.None);

        Assert.Equal(15, schedule.CurrentMatchupPeriod);
        Assert.Equal(
            [
                (14, 1, 6),
                (14, 10, 4),
                (14, 7, 5),
                (14, 8, 9),
                (14, 3, 2),
                (15, 9, (int?)null),
                (15, 10, 7),
                (15, 6, 2),
                (15, 8, null),
                (15, 5, 4),
                (15, 3, 1),
            ],
            schedule.Entries.Select(e => (e.MatchupPeriodId, e.HomeTeamId!.Value, e.AwayTeamId))
        );
    }

    [Fact]
    public async Task GetScheduleAsync_Leaves_The_Period_Null_When_Status_Names_None()
    {
        _stub.AddJson($"{League}?view=mMatchup", """{ "schedule": [] }""");

        var schedule = await _client.GetScheduleAsync(2025, "123", CancellationToken.None);

        Assert.Null(schedule.CurrentMatchupPeriod);
        Assert.Empty(schedule.Entries);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "schedule": null }""")]
    [InlineData("""{ "schedule": {} }""")]
    public async Task GetScheduleAsync_Throws_When_The_Schedule_Array_Is_Missing_Or_Malformed(
        string json
    )
    {
        // A payload without a schedule is not a season with no pairings (docs/adr/0004).
        _stub.AddJson($"{League}?view=mMatchup", json);

        await Assert.ThrowsAsync<JsonException>(() =>
            _client.GetScheduleAsync(2025, "123", CancellationToken.None)
        );
    }

    [Fact]
    public async Task GetRostersAsync_Returns_Empty_For_A_League_With_No_Teams()
    {
        _stub.AddJson($"{League}?view=mRoster", """{ "teams": [] }""");

        var teams = await _client.GetRostersAsync(2025, "123", CancellationToken.None);

        Assert.Empty(teams);
    }

    // mSettings carries lineup slot counts at settings.rosterSettings.lineupSlotCounts, keyed by
    // slot id (cwendt94/espn-api football/settings.py; see the wiki's roster slot evidence).
    private const string SettingsWithSlots = """
        { "settings": { "name": "Demo", "rosterSettings": { "lineupSlotCounts": { "0": 1, "17": 0, "20": 6 } } } }
        """;

    [Fact]
    public async Task GetLeagueWebsiteAsync_Reads_Lineup_Slot_Counts_And_Keeps_Them_On_Disk()
    {
        _stub.AddJson($"{League}?view=mSettings&view=mTeam&view=mTeamOwners", SettingsWithSlots);

        var fresh = await _client.GetLeagueWebsiteAsync(2025, "123", CancellationToken.None);
        using var coldCache = new MemoryCache(new MemoryCacheOptions());
        var fromDisk = await new EspnApiClient(
            new FakeFactory(_http),
            coldCache,
            new FakePaths(_dataDir)
        ).GetLeagueWebsiteAsync(2025, "123", CancellationToken.None);

        var expected = new Dictionary<string, int>
        {
            ["0"] = 1,
            ["17"] = 0,
            ["20"] = 6,
        };
        Assert.Equal(expected, fresh?.Settings?.RosterSettings?.LineupSlotCounts);
        Assert.Equal(expected, fromDisk?.Settings?.RosterSettings?.LineupSlotCounts);
        Assert.Single(_stub.RequestedPaths, p => p.Contains("mSettings"));
    }

    [Fact]
    public async Task GetLeagueWebsiteAsync_Refetches_A_Disk_Cache_Written_Without_Slot_Counts()
    {
        // A cache file from before lineup slots were kept would otherwise hide them for 7 days.
        Directory.CreateDirectory(Path.Combine(_dataDir, "espn", "leagues"));
        await File.WriteAllTextAsync(
            Path.Combine(_dataDir, "espn", "leagues", "2025-123-website.json"),
            $$"""{ "Season": 2025, "LeagueId": "123", "LeagueName": "Old", "FetchedAtUtc": "{{DateTimeOffset.UtcNow:O}}" }"""
        );
        _stub.AddJson($"{League}?view=mSettings&view=mTeam&view=mTeamOwners", SettingsWithSlots);

        var site = await _client.GetLeagueWebsiteAsync(2025, "123", CancellationToken.None);

        Assert.NotNull(site?.Settings?.RosterSettings?.LineupSlotCounts);
        Assert.Equal("Demo", site.Settings.Name);
    }

    private sealed class FakePaths(string dir) : IAppDataPathProvider
    {
        public string GetDataDirectory() => dir;
    }
}
