using System.Net;
using System.Text.Json;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace FantasyFootball.Infrastructure.Tests.Sleeper;

// Bye weeks (#36): each ESPN pro team carries byeWeek in the public proTeamSchedules_wl payload the
// kickoff guard already reads and caches. Week 13 of 2026 is current; KC is on bye in week 13,
// NE in week 9 and WSH (Sleeper's WAS) in week 11.
public sealed class NflByeWeekSourceTests : IDisposable
{
    private const string EspnPath = "apis/v3/games/ffl/seasons/2026?view=proTeamSchedules_wl";

    private readonly SleeperFixture _sleeper = new();
    private readonly StubHttpMessageHandler _espn = new();
    private readonly HttpClient _espnHttp;

    public NflByeWeekSourceTests()
    {
        _espnHttp = new HttpClient(_espn, disposeHandler: false);
        _espn.AddJson(EspnPath, Schedule(("KC", 13), ("NE", 9), ("Wsh", 11)));
    }

    public void Dispose()
    {
        _espnHttp.Dispose();
        _espn.Dispose();
        _sleeper.Dispose();
    }

    private NflByeWeekSource Source() =>
        new(
            _sleeper.Reader,
            new EspnProTeamScheduleReader(new FakeFactory(_espnHttp), _sleeper.Clock),
            NullLogger<NflByeWeekSource>.Instance
        );

    [Fact]
    public async Task A_team_ESPN_lists_has_its_bye_week()
    {
        var byes = await Source().GetAsync();

        Assert.Equal(9, byes.ByeWeekOf("NE"));
    }

    [Theory]
    [InlineData("WAS")]
    [InlineData("WSH")]
    [InlineData("was")]
    public async Task Team_codes_join_across_the_two_providers(string team)
    {
        var byes = await Source().GetAsync();

        Assert.Equal(11, byes.ByeWeekOf(team));
    }

    [Theory]
    [InlineData("ZZZ")]
    [InlineData("")]
    [InlineData(null)]
    public async Task An_unmatched_team_or_no_team_has_no_bye_week(string? team)
    {
        var byes = await Source().GetAsync();

        Assert.Null(byes.ByeWeekOf(team));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task A_failed_ESPN_read_leaves_every_bye_week_unknown_and_never_throws(
        HttpStatusCode status
    )
    {
        _espn.AddJson(EspnPath, "{}", status);

        var byes = await Source().GetAsync();

        Assert.Null(byes.ByeWeekOf("KC"));
        Assert.False(byes.IsOnByeThisWeek("KC"));
    }

    [Fact]
    public async Task A_payload_that_is_not_a_schedule_leaves_every_bye_week_unknown()
    {
        _espn.AddJson(EspnPath, "[1, 2]");

        var byes = await Source().GetAsync();

        Assert.Null(byes.ByeWeekOf("KC"));
    }

    [Fact]
    public async Task A_failed_Sleeper_state_read_leaves_every_bye_week_unknown()
    {
        _sleeper.Stub.AddJson("v1/state/nfl", "{}", HttpStatusCode.InternalServerError);

        var byes = await Source().GetAsync();

        Assert.Null(byes.ByeWeekOf("KC"));
    }

    [Fact]
    public async Task A_team_is_on_a_bye_this_week_only_in_its_bye_week()
    {
        var byes = await Source().GetAsync();

        Assert.True(byes.IsOnByeThisWeek("KC"));
        Assert.False(byes.IsOnByeThisWeek("NE"));
        Assert.False(byes.IsOnByeThisWeek("ZZZ"));
        Assert.False(byes.IsOnByeThisWeek(null));
    }

    [Theory]
    [InlineData("off")]
    [InlineData("pre")]
    [InlineData("post")]
    public async Task Outside_the_regular_season_nobody_is_on_a_bye_this_week(string seasonType)
    {
        _sleeper.ServeState(seasonType, week: 13);

        var byes = await Source().GetAsync();

        Assert.False(byes.IsOnByeThisWeek("KC"));
        Assert.Equal(13, byes.ByeWeekOf("KC")); // the bye week itself is still known
    }

    [Fact]
    public async Task A_read_the_caller_cancels_propagates()
    {
        using var cts = new CancellationTokenSource();
        _espn.AddResponder(
            EspnPath,
            _ =>
            {
                cts.Cancel();
                throw new OperationCanceledException(cts.Token);
            }
        );

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Source().GetAsync(cts.Token));
    }

    [Fact]
    public async Task The_schedule_is_read_once_an_hour()
    {
        var source = Source();

        await source.GetAsync();
        _sleeper.Clock.Now += TimeSpan.FromMinutes(59);
        await source.GetAsync();

        Assert.Single(_espn.RequestedPaths, p => p == EspnPath);
    }

    // ESPN's proTeamSchedules_wl, trimmed to the fields a bye week needs.
    private static string Schedule(params (string Abbrev, int ByeWeek)[] teams) =>
        JsonSerializer.Serialize(
            new
            {
                settings = new
                {
                    proTeams = teams.Select(
                        (t, i) =>
                            new
                            {
                                id = i + 1,
                                abbrev = t.Abbrev,
                                byeWeek = t.ByeWeek,
                                proGamesByScoringPeriod = new Dictionary<string, object>(),
                            }
                    ),
                },
            }
        );
}
