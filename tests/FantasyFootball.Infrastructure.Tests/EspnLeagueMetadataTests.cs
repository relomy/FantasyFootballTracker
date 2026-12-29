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

// League metadata over the real client, a stubbed ESPN and a temp directory: team and owner
// naming, the refetch rule and what the cache keeps.
public sealed class EspnLeagueMetadataTests : IDisposable
{
    private const string League = "apis/v3/games/ffl/seasons/2025/segments/0/leagues/123";
    private const string Website = $"{League}?view=mSettings&view=mTeam&view=mTeamOwners";
    private const string Roster = $"{League}?view=mRoster&view=mTeam";

    private readonly string _dataDir = Path.Combine(
        Path.GetTempPath(),
        $"espn-metadata-tests-{Guid.NewGuid():N}"
    );
    private readonly StubHttpMessageHandler _stub = new();
    private readonly HttpClient _http;
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly EspnApiClient _client;
    private readonly EspnLeagueMetadata _metadata;

    public EspnLeagueMetadataTests()
    {
        _http = new HttpClient(_stub, disposeHandler: false)
        {
            BaseAddress = new Uri("https://lm-api-reads.fantasy.espn.com/"),
        };
        _client = new EspnApiClient(new FakeFactory(_http));
        _metadata = new EspnLeagueMetadata(_client, _cache, new FakePaths(_dataDir));
        _stub.AddJson(Roster, """{ "teams": [ { "id": 1 }, { "id": 2 }, { "id": 3 } ] }""");
    }

    public void Dispose()
    {
        _http.Dispose();
        _stub.Dispose();
        _cache.Dispose();
        if (Directory.Exists(_dataDir))
            Directory.Delete(_dataDir, recursive: true);
    }

    // A league where each team's first owner is named differently.
    private const string Members = """
        { "members": [
            { "id": "{A}", "displayName": "annlee", "firstName": "Ann", "lastName": "Lee" },
            { "id": "{B}", "displayName": "bobby" },
            { "id": "{C}", "firstName": " Cy ", "lastName": "" }
          ],
          "teams": [
            { "id": 1, "abbrev": "ONE", "owners": ["{a}", "{B}"] },
            { "id": 2, "abbrev": "TWO", "owners": ["{B}"] },
            { "id": 3, "abbrev": " ", "owners": ["{C}", ""] }
          ] }
        """;

    private async Task<IReadOnlyList<EspnTeamRoster>> ReadRostersAsync(
        EspnLeagueMetadata? metadata = null
    )
    {
        var view = await (metadata ?? _metadata).GetAsync(2025, "123", CancellationToken.None);
        return await _client.GetRostersAsync(2025, "123", view, CancellationToken.None);
    }

    [Fact]
    public async Task A_roster_names_its_owner_by_first_and_last_name_then_display_name()
    {
        _stub.AddJson(Website, Members);

        var teams = await ReadRostersAsync();

        Assert.Equal(["Ann Lee", "bobby", "Cy"], teams.Select(t => t.Owner));
    }

    [Fact]
    public async Task A_team_with_no_full_name_is_named_by_abbrev_and_keeps_every_owner_swid()
    {
        _stub.AddJson(Website, Members);

        var teams = await ReadRostersAsync();

        Assert.Equal(["ONE", "TWO", "Team 3"], teams.Select(t => t.TeamName));
        Assert.Equal(["{a}", "{B}"], teams[0].OwnerSwids);
        Assert.Equal(["{C}"], teams[2].OwnerSwids);
    }

    // Every team shares an abbreviation, so only the full name tells them apart.
    private const string NamedTeams = """
        { "settings": { "rosterSettings": { "lineupSlotCounts": { "0": 1 } } },
          "teams": [
            { "id": 1, "abbrev": "SAME", "name": " Invented Otters " },
            { "id": 2, "abbrev": "SAME", "name": "Imaginary Walruses" },
            { "id": 3, "abbrev": "SAME", "name": " " },
            { "id": 4 }
          ] }
        """;

    [Fact]
    public async Task A_team_is_named_by_its_full_name_then_abbrev_the_same_cold_and_cached()
    {
        _stub.AddJson(Website, NamedTeams);

        _stub.AddJson(
            Roster,
            """{ "teams": [ { "id": 1 }, { "id": 2 }, { "id": 3 }, { "id": 4 } ] }"""
        );

        var cold = await ReadRostersAsync();
        using var freshMemory = new MemoryCache(new MemoryCacheOptions());
        var fromDisk = await ReadRostersAsync(
            new EspnLeagueMetadata(_client, freshMemory, new FakePaths(_dataDir))
        );

        string[] expected = ["Invented Otters", "Imaginary Walruses", "SAME", "Team 4"];
        Assert.Equal(expected, cold.Select(t => t.TeamName));
        Assert.Equal(expected, fromDisk.Select(t => t.TeamName));
        Assert.Single(_stub.RequestedPaths, p => p == Website);
    }

    [Fact]
    public async Task A_disk_file_that_kept_abbreviations_as_names_is_refetched()
    {
        // Well formed and recent, but written when a team's name was its abbreviation.
        await WriteCacheFileAsync(
            $$"""
            { "Season": 2025, "LeagueId": "123",
              "Teams": { "1": { "Name": "SAME", "OwnerName": "", "OwnerSwids": [] } },
              "LineupSlotCounts": { "0": 1 },
              "FetchedAtUtc": "{{DateTimeOffset.UtcNow:O}}" }
            """
        );
        _stub.AddJson(Website, NamedTeams);

        var teams = await ReadRostersAsync();

        Assert.Equal("Invented Otters", teams[0].TeamName);
        Assert.Single(_stub.RequestedPaths, p => p == Website);
    }

    [Fact]
    public async Task A_team_the_website_does_not_list_is_named_by_id_with_no_owner()
    {
        _stub.AddJson(Website, """{ "teams": [ { "id": 1, "abbrev": "ONE" } ] }""");

        var teams = await ReadRostersAsync();

        Assert.Equal(["ONE", "Team 2", "Team 3"], teams.Select(t => t.TeamName));
        Assert.Equal(["", "", ""], teams.Select(t => t.Owner));
        Assert.All(teams, t => Assert.Empty(t.OwnerSwids));
    }

    [Fact]
    public async Task A_duplicate_team_or_member_keeps_the_first_and_a_team_with_id_zero_is_dropped()
    {
        _stub.AddJson(
            Website,
            """
            { "members": [
                { "id": "{A}", "firstName": "Ann", "lastName": "Lee" },
                { "id": "{a}", "firstName": "Zed", "lastName": "Zee" }
              ],
              "teams": [
                { "id": 1, "abbrev": "ONE", "owners": ["{A}"] },
                { "id": 1, "abbrev": "DUP", "owners": ["{a}"] },
                { "id": 0, "abbrev": "ZERO", "owners": ["{A}"] }
              ] }
            """
        );

        var view = await _metadata.GetAsync(2025, "123", CancellationToken.None);

        Assert.Equal([1], view.Teams.Keys);
        Assert.Equal(("ONE", "Ann Lee"), (view.TeamName(1), view.OwnerName(1)));
        Assert.Equal("Team 0", view.TeamName(0));
    }

    [Fact]
    public async Task A_member_with_no_display_name_is_named_the_same_cold_and_cached()
    {
        _stub.AddJson(
            Website,
            """
            { "settings": { "rosterSettings": { "lineupSlotCounts": { "0": 1 } } },
              "members": [ { "id": "{A}", "firstName": "Ann", "lastName": "Lee" } ],
              "teams": [ { "id": 1, "abbrev": "ONE", "owners": ["{A}"] } ] }
            """
        );

        var cold = await ReadRostersAsync();
        var sameProcess = await ReadRostersAsync();
        using var freshMemory = new MemoryCache(new MemoryCacheOptions());
        var fromDisk = await ReadRostersAsync(
            new EspnLeagueMetadata(_client, freshMemory, new FakePaths(_dataDir))
        );

        Assert.Equal("Ann Lee", cold[0].Owner);
        Assert.Equal("Ann Lee", sameProcess[0].Owner);
        Assert.Equal("Ann Lee", fromDisk[0].Owner);
        Assert.Single(_stub.RequestedPaths, p => p == Website);
    }

    [Fact]
    public async Task A_cached_read_gives_the_same_view_as_a_cold_one()
    {
        _stub.AddJson(Website, Members);
        var cold = await _metadata.GetAsync(2025, "123", CancellationToken.None);
        using var freshMemory = new MemoryCache(new MemoryCacheOptions());

        var warm = await new EspnLeagueMetadata(
            _client,
            freshMemory,
            new FakePaths(_dataDir)
        ).GetAsync(2025, "123", CancellationToken.None);

        Assert.Equal(cold.Teams.Keys, warm.Teams.Keys);
        Assert.All(cold.Teams, kv =>
        {
            Assert.Equal(kv.Value.Name, warm.Teams[kv.Key].Name);
            Assert.Equal(kv.Value.OwnerName, warm.Teams[kv.Key].OwnerName);
            Assert.Equal(kv.Value.OwnerSwids, warm.Teams[kv.Key].OwnerSwids);
        });
    }

    // mSettings carries lineup slot counts at settings.rosterSettings.lineupSlotCounts, keyed by
    // slot id (cwendt94/espn-api football/settings.py; see the wiki's roster slot evidence).
    private const string SettingsWithSlots = """
        { "settings": { "name": "Demo", "rosterSettings": { "lineupSlotCounts": { "0": 1, "17": 0, "20": 6 } } } }
        """;

    [Fact]
    public async Task Lineup_slot_counts_are_read_and_kept_on_disk()
    {
        _stub.AddJson(Website, SettingsWithSlots);

        var fresh = await _metadata.GetAsync(2025, "123", CancellationToken.None);
        using var coldMemory = new MemoryCache(new MemoryCacheOptions());
        var fromDisk = await new EspnLeagueMetadata(
            _client,
            coldMemory,
            new FakePaths(_dataDir)
        ).GetAsync(2025, "123", CancellationToken.None);

        var expected = new Dictionary<string, int>
        {
            ["0"] = 1,
            ["17"] = 0,
            ["20"] = 6,
        };
        Assert.Equal(expected, fresh.LineupSlotCounts);
        Assert.Equal(expected, fromDisk.LineupSlotCounts);
        Assert.Single(_stub.RequestedPaths, p => p.Contains("mSettings"));
    }

    [Fact]
    public async Task A_disk_file_written_without_slot_counts_is_refetched()
    {
        // A cache file from before lineup slots were kept would otherwise hide them for 7 days.
        await WriteCacheFileAsync(
            $$"""{ "Version": 2, "Season": 2025, "LeagueId": "123", "Teams": {}, "FetchedAtUtc": "{{DateTimeOffset.UtcNow:O}}" }"""
        );
        _stub.AddJson(Website, SettingsWithSlots);

        var view = await _metadata.GetAsync(2025, "123", CancellationToken.None);

        Assert.NotNull(view.LineupSlotCounts);
        Assert.Single(_stub.RequestedPaths, p => p == Website);
    }

    [Fact]
    public async Task A_disk_file_in_the_old_format_is_refetched_not_failed()
    {
        // Before the resolved view, a file kept members and team meta and had no Teams.
        await WriteCacheFileAsync(
            $$"""
            { "Season": 2025, "LeagueId": "123", "LeagueName": "Old",
              "SwidToEspnMember": { "{A}": { "id": "{A}", "displayName": "annlee" } },
              "TeamMeta": { "1": { "TeamAbbrev": "ONE", "Owners": ["{A}"], "OwnerNames": ["annlee"] } },
              "LineupSlotCounts": { "0": 1 },
              "FetchedAtUtc": "{{DateTimeOffset.UtcNow:O}}" }
            """
        );
        _stub.AddJson(Website, Members);

        var teams = await ReadRostersAsync();

        Assert.Equal("Ann Lee", teams[0].Owner);
        Assert.Single(_stub.RequestedPaths, p => p == Website);
    }

    [Theory]
    [InlineData("""{ "Name": "ONE", "OwnerName": null, "OwnerSwids": ["{A}"] }""")]
    [InlineData("""{ "Name": "ONE", "OwnerName": "Ann Lee", "OwnerSwids": null }""")]
    [InlineData("null")]
    public async Task A_disk_file_with_a_null_team_field_is_refetched_not_failed(string team)
    {
        await WriteCacheFileAsync(
            $$"""
            { "Version": 2, "Season": 2025, "LeagueId": "123", "Teams": { "1": {{team}} },
              "LineupSlotCounts": { "0": 1 },
              "FetchedAtUtc": "{{DateTimeOffset.UtcNow:O}}" }
            """
        );
        _stub.AddJson(Website, Members);

        var view = await _metadata.GetAsync(2025, "123", CancellationToken.None);

        Assert.Equal("Ann Lee", view.Teams[1].NamedOwner);
        Assert.Equal(["{a}", "{B}"], view.Teams[1].OwnerSwids);
        Assert.Single(_stub.RequestedPaths, p => p == Website);
    }

    [Fact]
    public async Task A_disk_file_older_than_seven_days_is_refetched()
    {
        await WriteCacheFileAsync(
            $$"""
            { "Version": 2, "Season": 2025, "LeagueId": "123", "Teams": {}, "LineupSlotCounts": { "0": 1 },
              "FetchedAtUtc": "{{DateTimeOffset.UtcNow.AddDays(-8):O}}" }
            """
        );
        _stub.AddJson(Website, Members);

        var view = await _metadata.GetAsync(2025, "123", CancellationToken.None);

        Assert.Equal(3, view.Teams.Count);
    }

    [Fact]
    public async Task A_failed_website_read_throws_for_the_caller_to_handle()
    {
        _stub.AddJson(Website, "{}", System.Net.HttpStatusCode.InternalServerError);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            _metadata.GetAsync(2025, "123", CancellationToken.None)
        );
    }

    [Fact]
    public async Task A_roster_payload_without_a_teams_array_still_throws_after_naming()
    {
        _stub.AddJson(Website, Members);
        _stub.AddJson(Roster, "{}");

        await Assert.ThrowsAsync<JsonException>(() => ReadRostersAsync());
    }

    private async Task WriteCacheFileAsync(string json)
    {
        var dir = Path.Combine(_dataDir, "espn", "leagues");
        Directory.CreateDirectory(dir);
        await File.WriteAllTextAsync(Path.Combine(dir, "2025-123-website.json"), json);
    }

    private sealed class FakePaths(string dir) : IAppDataPathProvider
    {
        public string GetDataDirectory() => dir;
    }
}
