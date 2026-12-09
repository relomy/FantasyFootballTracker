using System.Net;
using System.Text.Json;

namespace FantasyFootball.Api.Tests;

// The Fantasy Footballers (FFBs) as an Expert panel: their public page's embedded rankings, joined
// to the leagues by normalised name, team and position. Their one page names every position.
public sealed partial class WaiverRanksApiTests
{
    private const string Ffbs = "?panel=fantasyFootballers";

    private static string[] Names(IEnumerable<JsonElement> entries) =>
        [
            .. entries.Select(e =>
                (e.TryGetProperty("player", out var p) ? p : e.GetProperty("unmatched"))
                    .GetProperty("fullName")
                    .GetString()!
            ),
        ];

    [Fact]
    public async Task FFBs_RBs_are_in_consensus_order_numbered_among_RBs_only()
    {
        await using var host = new Host(apiKey: null);

        var body = await host.ReadAsync(Ffbs);

        Assert.Equal("ready", State(body));
        Assert.Equal("fantasyFootballers", body.GetProperty("panel").GetString());
        Assert.Equal(13, body.GetProperty("week").GetInt32());
        Assert.Equal(Saturday, body.GetProperty("lastUpdatedUtc").GetDateTimeOffset());
        var rbs = Rbs(body);
        // The first consensus place is a WR; the rows are not in consensus order on the page.
        Assert.Equal(["RB1", "RB2", "RB3", "RB4", "RB5"], Strings(rbs, "waiverRank"));
        Assert.Equal(
            ["Player Four", "Nobody Atall", "Zoë O'Fallback", "Milt Thirdman", "Player One"],
            Names(rbs)
        );
        Assert.Equal(5, Ranking(body, "RB").GetProperty("totalRanked").GetInt32());
        Assert.Equal("""{"state":"freeAgent"}""", Availability(rbs[0], "L1"));
        Assert.Equal("unowned", rbs[0].GetProperty("ownershipHeadline").GetString());
        Assert.Equal("""{"state":"owned"}""", Availability(rbs[4], "L1"));
        // No expert note, no player link and no per-analyst rank.
        Assert.Equal(
            ["player", "waiverRank", "faabRange", "leagues", "ownershipHeadline"],
            rbs[0].EnumerateObject().Select(p => p.Name)
        );
    }

    // Rows are in consensus order: the page's own strings, a 0-0 pair, nulls and unreadable values.
    [Fact]
    public async Task FFBs_entries_carry_the_FAAB_range_as_given_and_none_when_absent_or_unreadable()
    {
        var rbs = await FfbsRbsAsync(
            FantasyFootballersStub.Row(
                1,
                "Player Four",
                "SF",
                "RB",
                1,
                faabLow: "0",
                faabHigh: "15"
            ),
            FantasyFootballersStub.Row(
                2,
                "Nobody Atall",
                "SF",
                "RB",
                2,
                faabLow: "0",
                faabHigh: "0"
            ),
            FantasyFootballersStub.Row(
                3,
                "Player One",
                "SF",
                "RB",
                3,
                faabLow: null,
                faabHigh: null
            ),
            FantasyFootballersStub.Row(
                4,
                "Rex Suffixton",
                "SF",
                "RB",
                4,
                faabLow: "n/a",
                faabHigh: "9"
            ),
            FantasyFootballersStub.Row(
                5,
                "Zoé O'Fallback",
                "JAC",
                "RB",
                5,
                faabLow: "5",
                faabHigh: null
            ),
            FantasyFootballersStub.Row(
                6,
                "Milt Thirdman III",
                "SF",
                "RB",
                6,
                faabLow: "12",
                faabHigh: "3"
            )
        );

        Assert.Equal(6, rbs.Length);
        Assert.Equal("""{"low":0,"high":15}""", FaabRange(rbs[0]));
        Assert.Equal("""{"low":0,"high":0}""", FaabRange(rbs[1]));
        Assert.All(rbs[2..], r => Assert.Null(FaabRange(r)));
    }

    [Fact]
    public async Task A_FFBs_page_may_give_the_FAAB_bounds_as_numbers()
    {
        await using var host = new Host(apiKey: null);
        host.Stubs.FantasyFootballers.Html = FantasyFootballersStub
            .Page(rankings: FantasyFootballersStub.Row(1, "Player Four", "SF", "RB", 1))
            .Replace("\"faab_low\":\"0\",\"faab_high\":\"10\"", "\"faab_low\":3,\"faab_high\":7.5");

        var rbs = Rbs(await host.ReadAsync(Ffbs));

        Assert.Equal("""{"low":3,"high":7.5}""", FaabRange(rbs[0]));
    }

    [Fact]
    public async Task A_FFBs_page_whose_FAAB_values_are_not_numbers_still_ranks_every_player()
    {
        await using var host = new Host(apiKey: null);
        host.Stubs.FantasyFootballers.Html = FantasyFootballersStub
            .Page(rankings: FantasyFootballersStub.Row(1, "Player Four", "SF", "RB", 1))
            .Replace("\"faab_low\":\"0\",\"faab_high\":\"10\"", "\"faab_low\":{},\"faab_high\":7");

        var rbs = Rbs(await host.ReadAsync(Ffbs));

        Assert.Equal(["p4"], rbs.Select(PlayerId));
        Assert.Null(FaabRange(rbs[0]));
    }

    [Fact]
    public async Task FPros_entries_carry_no_FAAB_range()
    {
        await using var host = new Host();

        var rbs = Rbs(await host.ReadAsync());

        Assert.All(rbs, r => Assert.Null(FaabRange(r)));
    }

    private static string? FaabRange(JsonElement entry) =>
        entry.TryGetProperty("faabRange", out var range) ? range.GetRawText() : null;

    private static async Task<JsonElement[]> FfbsRbsAsync(params string[] rows)
    {
        await using var host = new Host(apiKey: null);
        host.Stubs.FantasyFootballers.Html = FantasyFootballersStub.Page(
            rankings: string.Join(",", rows)
        );
        return Rbs(await host.ReadAsync(Ffbs));
    }

    // The page's own spellings: an accent, an apostrophe and a suffix the catalog lacks.
    [Fact]
    public async Task FFBs_names_join_despite_accents_punctuation_and_suffixes()
    {
        var rbs = await FfbsRbsAsync(
            FantasyFootballersStub.Row(1, "Zoé O'Fallback", "JAC", "RB", 1),
            FantasyFootballersStub.Row(2, "Milt Thirdman III", "SF", "RB", 2),
            FantasyFootballersStub.Row(3, "Rex Suffixton", "SF", "RB", 3)
        );

        Assert.Equal(["p5", "p9", "p10"], rbs.Select(PlayerId));
    }

    [Fact]
    public async Task An_FFBs_player_the_app_cannot_pin_down_stays_unmatched_in_every_league()
    {
        var rbs = await FfbsRbsAsync(
            FantasyFootballersStub.Row(1, "Nobody Atall", "SF", "RB", 1),
            FantasyFootballersStub.Row(2, "Twin Namesake", "SF", "RB", 2), // two players answer
            FantasyFootballersStub.Row(3, "Teamless Runner", "FA", "RB", 3),
            FantasyFootballersStub.Row(4, "Player Four", "SF", "RB", 4),
            FantasyFootballersStub.Row(5, "Player Four", "SF", "RB", 5) // p4 is taken
        );

        Assert.Equal([null, null, null, "p4", null], rbs.Select(PlayerId));
        Assert.Equal(["RB1", "RB2", "RB3", "RB4", "RB5"], Strings(rbs, "waiverRank"));
        Assert.All(
            rbs.Where(r => PlayerId(r) is null),
            r => Assert.Equal(UnmatchedLeague, Availability(r, "L1"))
        );
        Assert.Equal("unknown", rbs[1].GetProperty("ownershipHeadline").GetString());
    }

    [Fact]
    public async Task FFBs_needs_no_key_and_is_read_only_when_asked_for()
    {
        await using var host = new Host(apiKey: null);

        var ffbs = await host.ReadAsync(Ffbs);
        var fpros = await host.ReadAsync();

        Assert.Equal("ready", State(ffbs));
        Assert.Equal("notConfigured", State(fpros));
        Assert.Equal(
            ["https://www.thefantasyfootballers.com/fantasy-football-waivers/"],
            host.Stubs.FantasyFootballers.Requests.Select(r => r.AbsoluteUri)
        );
        Assert.Empty(host.Stubs.FantasyPros.Requests);
    }

    [Fact]
    public async Task Asking_for_FPros_does_not_read_the_FFBs_page()
    {
        await using var host = new Host();

        await host.ReadAsync();

        Assert.Empty(host.Stubs.FantasyFootballers.Requests);
    }

    [Fact]
    public async Task The_FFBs_page_is_fetched_once_in_6_hours_and_a_failed_refresh_serves_the_last_copy_stale()
    {
        await using var host = new Host(apiKey: null);
        await host.ReadAsync(Ffbs);

        host.Clock.Now = Saturday.AddHours(6).AddSeconds(-1);
        await host.ReadAsync(Ffbs);
        Assert.Single(host.Stubs.FantasyFootballers.Requests);

        host.Clock.Now = Saturday.AddHours(6);
        host.Stubs.FantasyFootballers.Status = HttpStatusCode.ServiceUnavailable;
        var stale = await host.ReadAsync(Ffbs);

        Assert.Equal(2, host.Stubs.FantasyFootballers.Requests.Count);
        Assert.Equal("ready", State(stale));
        Assert.True(stale.GetProperty("isStale").GetBoolean());
        Assert.Equal(Saturday, stale.GetProperty("lastUpdatedUtc").GetDateTimeOffset());
        Assert.Equal(5, Rbs(stale).Length);
    }

    // The week the page names is its own; Sleeper's decides, and last week's is never shown.
    [Fact]
    public async Task A_page_naming_another_week_is_not_published()
    {
        await using var host = new Host(apiKey: null);
        host.Stubs.FantasyFootballers.Html = FantasyFootballersStub.Page(week: 12);

        var body = await host.ReadAsync(Ffbs);

        Assert.Equal(
            """{"state":"notPublished","panel":"fantasyFootballers","week":13}""",
            body.GetRawText()
        );
    }

    [Theory]
    [InlineData("<html>Loading...</html>")] // no data on the page
    [InlineData("<script>window.tool.waiverRankings.data = {\"week\":13,</script>")] // cut short
    [InlineData(
        "<script>window.tool.waiverRankings.data = {\"week\":13,\"rankings\":[{\"name\":\"X\"}]};</script>"
    )] // a row lacks what it needs
    [InlineData(
        "<script>window.tool.waiverRankings.data = {\"week\":13,\"rankings\":[]};</script>"
    )] // the defense list is missing, as after a format change
    public async Task An_unreadable_FFBs_page_is_unavailable_and_FPros_is_unaffected(string html)
    {
        await using var host = new Host();
        host.Stubs.FantasyFootballers.Html = html;

        var ffbs = await host.ReadAsync(Ffbs);
        var fpros = await host.ReadAsync();

        Assert.Equal("""{"state":"unavailable","panel":"fantasyFootballers"}""", ffbs.GetRawText());
        Assert.Equal("ready", State(fpros));
    }

    [Fact]
    public async Task A_failed_FPros_read_does_not_break_FFBs()
    {
        await using var host = new Host();
        host.Stubs.FantasyPros.Status = HttpStatusCode.ServiceUnavailable;

        var fpros = await host.ReadAsync();
        var ffbs = await host.ReadAsync(Ffbs);

        Assert.Equal("unavailable", State(fpros));
        Assert.Equal("ready", State(ffbs));
    }

    [Fact]
    public async Task An_FFBs_outage_with_no_good_copy_is_unavailable_not_empty()
    {
        await using var host = new Host(apiKey: null);
        host.Stubs.FantasyFootballers.Status = HttpStatusCode.InternalServerError;

        var body = await host.ReadAsync(Ffbs);

        Assert.Equal("unavailable", State(body));
    }

    [Fact]
    public async Task A_page_listing_nobody_at_any_position_is_not_published()
    {
        await using var host = new Host(apiKey: null);
        host.Stubs.FantasyFootballers.Html = FantasyFootballersStub.Page(
            rankings: "",
            defenses: ""
        );

        var body = await host.ReadAsync(Ffbs);

        Assert.Equal("notPublished", State(body));
    }

    [Fact]
    public async Task FFBs_ranks_every_position_numbered_within_it_with_defenses_from_their_own_list()
    {
        await using var host = new Host(apiKey: null);

        var body = await host.ReadAsync(Ffbs);

        Assert.Equal(
            ["QB", "RB", "WR", "TE", "DST"],
            Strings(body.GetProperty("positions").EnumerateArray(), "position")
        );
        // Consensus 5, 1 and 8 overall; each is first of its position.
        Assert.Equal(["QB1"], Strings(Entries(body, "QB"), "waiverRank"));
        Assert.Equal(["WR1"], Strings(Entries(body, "WR"), "waiverRank"));
        Assert.Equal(["TE1"], Strings(Entries(body, "TE"), "waiverRank"));
        Assert.Equal(["p14"], Entries(body, "QB").Select(PlayerId));
        Assert.Equal(["p2"], Entries(body, "WR").Select(PlayerId));
        Assert.Equal(["p15"], Entries(body, "TE").Select(PlayerId));
        // The defense list is in its own consensus order, joined by team code.
        var defenses = Entries(body, "DST");
        Assert.Equal(["DST1", "DST2", "DST3"], Strings(defenses, "waiverRank"));
        Assert.Equal(["JAX", "WAS", "HOU"], defenses.Select(PlayerId));
        Assert.Equal(3, Ranking(body, "DST").GetProperty("totalRanked").GetInt32());
        Assert.Equal("""{"state":"freeAgent"}""", Availability(defenses[0], "L1"));
        Assert.Single(host.Stubs.FantasyFootballers.Requests);
    }

    [Fact]
    public async Task An_FFBs_defense_has_No_roster_slot_in_a_league_without_a_DEF_slot()
    {
        await using var host = new Host(apiKey: null, leagues: "L1,L2");
        host.Stubs.SleeperProvider.LineupPositions["L1"] = new HashSet<string> { "QB", "RB" };
        host.Stubs.SleeperProvider.LineupPositions["L2"] = new HashSet<string> { "RB", "DEF" };

        var jax = Entries(await host.ReadAsync(Ffbs), "DST")[0];

        Assert.Equal("""{"state":"noRosterSlot"}""", Availability(jax, "L1"));
        Assert.Equal("""{"state":"freeAgent"}""", Availability(jax, "L2"));
    }

    [Fact]
    public async Task An_FFBs_defense_the_catalog_lacks_stays_unmatched_and_Unknown_never_Free_agent()
    {
        await using var host = new Host(apiKey: null);
        host.Stubs.FantasyFootballers.Html = FantasyFootballersStub.Page(
            defenses: FantasyFootballersStub.Row(1, "Invented Defense", "XXX", "D", 21)
        );

        var defense = Entries(await host.ReadAsync(Ffbs), "DST").Single();

        Assert.Null(PlayerId(defense));
        Assert.Equal(UnmatchedLeague, Availability(defense, "L1"));
        Assert.Equal("unknown", defense.GetProperty("ownershipHeadline").GetString());
    }

    // The positions share one page, so an empty list at one is no reason to hide the rest.
    [Fact]
    public async Task A_position_the_page_lists_nobody_for_is_not_published_while_the_others_rank()
    {
        await using var host = new Host(apiKey: null);
        host.Stubs.FantasyFootballers.Html = FantasyFootballersStub.Page(
            rankings: FantasyFootballersStub.Row(1, "Player Two", "MIN", "WR", 1),
            defenses: ""
        );

        var body = await host.ReadAsync(Ffbs);

        Assert.Equal("ready", State(body));
        Assert.Equal(["WR1"], Strings(Entries(body, "WR"), "waiverRank"));
        Assert.Equal("""{"position":"QB","state":"notPublished"}""", Raw(body, "QB"));
        Assert.Equal("""{"position":"DST","state":"notPublished"}""", Raw(body, "DST"));
        Assert.Single(host.Stubs.FantasyFootballers.Requests);
    }

    [Fact]
    public async Task A_stale_FFBs_copy_keeps_every_position_of_the_last_good_page()
    {
        await using var host = new Host(apiKey: null);
        await host.ReadAsync(Ffbs);
        host.Clock.Now = Saturday.AddHours(6);
        host.Stubs.FantasyFootballers.Status = HttpStatusCode.ServiceUnavailable;

        var body = await host.ReadAsync(Ffbs);

        Assert.Equal("ready", State(body));
        Assert.True(body.GetProperty("isStale").GetBoolean());
        Assert.Equal(["DST1", "DST2", "DST3"], Strings(Entries(body, "DST"), "waiverRank"));
        Assert.Equal(["QB1"], Strings(Entries(body, "QB"), "waiverRank"));
    }
}
