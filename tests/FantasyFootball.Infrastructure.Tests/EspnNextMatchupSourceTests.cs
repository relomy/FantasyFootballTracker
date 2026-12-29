using System.Globalization;
using System.Net;
using System.Text.Json;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Tests.Http;
using FantasyFootball.Infrastructure.Tests.Sleeper;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Tests;

// The next matchup (#385) through INextMatchupSource. Week 13 of 2026 is current. SF plays at DAL,
// is on bye in week 14 and plays at KC in week 15; KC is on bye in week 13, then hosts DAL and SF.
// A defense's rank is its pro team id plus the position's ESPN id.
public sealed class EspnNextMatchupSourceTests : IDisposable
{
    private const string SchedulePath = "apis/v3/games/ffl/seasons/2026?view=proTeamSchedules_wl";
    private const string RatingsPath =
        "apis/v3/games/ffl/seasons/2026/segments/0/leagues/42?view=kona_player_info";

    private const int Dal = 6;
    private const int Kc = 12;
    private const int Sf = 25;

    private static readonly DateTimeOffset Week13 = SleeperFixture.Utc(12, 6, 21, 25);
    private static readonly DateTimeOffset Week14 = SleeperFixture.Utc(12, 13, 18);
    private static readonly DateTimeOffset Week15 = SleeperFixture.Utc(12, 20, 18);

    private readonly SleeperFixture _sleeper = new();
    private readonly StubHttpMessageHandler _espn = new();
    private readonly HttpClient _http;
    private readonly EspnDefenseRankReader _ranks;
    private readonly EspnProTeamScheduleReader _schedules;

    public EspnNextMatchupSourceTests()
    {
        _http = new HttpClient(_espn, disposeHandler: false)
        {
            BaseAddress = new Uri("https://lm-api-reads.fantasy.espn.com/"),
        };
        var factory = new FakeFactory(_http);
        _schedules = new EspnProTeamScheduleReader(factory, _sleeper.Clock);
        _ranks = new EspnDefenseRankReader(
            factory,
            new EspnDefenseRankCache(_sleeper.Clock),
            _sleeper.Reader,
            _schedules
        );
        _espn.AddJson(SchedulePath, Schedule());
        _espn.AddJson(RatingsPath, Ratings());
    }

    public void Dispose()
    {
        _http.Dispose();
        _espn.Dispose();
        _sleeper.Dispose();
    }

    private INextMatchupSource Source(params string[] espnLeagues)
    {
        var leagues = new LeaguesOptions { ["sleeper"] = ["L1"] };
        if (espnLeagues.Length > 0)
            leagues["espn"] = [.. espnLeagues];
        return new EspnNextMatchupSource(
            _ranks,
            _schedules,
            Options.Create(leagues),
            Options.Create(
                new EspnOptions
                {
                    Season = 2026,
                    EspnS2 = "",
                    Swid = "",
                }
            ),
            _sleeper.Clock,
            NullLogger<EspnNextMatchupSource>.Instance
        );
    }

    private Task<Checked<NextMatchup?, DefenseRankReason>?> ReadAsync(
        string? team,
        string? position = "RB"
    ) => Source("42").GetAsync(team, position, CancellationToken.None);

    private static Checked<NextMatchup?, DefenseRankReason> Matchup(
        int week,
        int weeksAway,
        bool afterBye,
        string opponent,
        int rank
    ) =>
        Checked<NextMatchup?, DefenseRankReason>.Of(
            new NextMatchup(
                week,
                weeksAway,
                afterBye,
                new OpponentDefense(opponent, rank, PointsAllowed: 10.5, AveragePointsAllowed: 20.5)
            )
        );

    private static Checked<NextMatchup?, DefenseRankReason> Nothing { get; } =
        Checked<NextMatchup?, DefenseRankReason>.Of(null);

    private static Checked<NextMatchup?, DefenseRankReason> Unknown(DefenseRankReason reason) =>
        Checked<NextMatchup?, DefenseRankReason>.Unknown(reason);

    [Fact]
    public async Task Before_kickoff_it_is_this_weeks_game()
    {
        _sleeper.Clock.Now = Week13.AddSeconds(-1);

        Assert.Equal(Matchup(13, 0, false, "DAL", 8), await ReadAsync("SF"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3600)]
    public async Task From_kickoff_it_is_the_following_game(int secondsAfter)
    {
        _sleeper.Clock.Now = Week13.AddSeconds(secondsAfter);

        Assert.Equal(Matchup(14, 1, false, "KC", 14), await ReadAsync("DAL"));
    }

    [Fact]
    public async Task A_bye_this_week_comes_before_next_weeks_game()
    {
        Assert.Equal(Matchup(14, 1, true, "DAL", 8), await ReadAsync("KC"));
    }

    [Fact]
    public async Task A_bye_next_week_comes_before_the_game_after_it()
    {
        _sleeper.Clock.Now = Week13;

        Assert.Equal(Matchup(15, 2, true, "KC", 14), await ReadAsync("SF"));
    }

    [Fact]
    public async Task A_kickoff_to_be_decided_has_not_kicked_off()
    {
        _espn.AddJson(SchedulePath, Schedule(week13ToBeDecided: true));
        _sleeper.Clock.Now = Week13.AddDays(1);

        Assert.Equal(Matchup(13, 0, false, "DAL", 8), await ReadAsync("SF"));
    }

    [Fact]
    public async Task With_no_games_left_there_is_nothing_to_show()
    {
        _sleeper.ServeState(week: 15);
        _sleeper.Clock.Now = Week15;

        Assert.Equal(Nothing, await ReadAsync("SF"));
    }

    [Theory]
    [InlineData("sf", "QB", 7)]
    [InlineData("SF", "TE", 10)]
    [InlineData("SF", "K", 11)]
    [InlineData("SF", "DEF", 22)]
    [InlineData("SF", "DST", 22)]
    [InlineData("SF", "D/ST", 22)]
    public async Task Each_rated_position_has_its_own_rank(string team, string position, int rank)
    {
        Assert.Equal(Matchup(13, 0, false, "DAL", rank), await ReadAsync(team, position));
    }

    [Theory]
    [InlineData("WAS")]
    [InlineData("WSH")]
    public async Task A_team_is_found_under_any_spelling(string team)
    {
        Assert.Equal(Matchup(13, 0, false, "JAX", 32), await ReadAsync(team));
    }

    [Theory]
    [InlineData(null, "RB")]
    [InlineData("", "RB")]
    [InlineData("FA", "RB")]
    [InlineData("SF", "LB")]
    [InlineData("SF", null)]
    public async Task No_team_or_an_unranked_position_is_nothing_and_reads_nothing(
        string? team,
        string? position
    )
    {
        Assert.Equal(Nothing, await ReadAsync(team, position));
        Assert.Empty(_espn.RequestedPaths);
    }

    [Fact]
    public async Task A_team_the_schedule_does_not_list_is_unknown()
    {
        Assert.Equal(Unknown(DefenseRankReason.TeamUnmatched), await ReadAsync("ZZZ"));
    }

    [Theory]
    [InlineData("pre")]
    [InlineData("off")]
    public async Task Outside_the_regular_season_it_is_not_offered(string seasonType)
    {
        _sleeper.ServeState(seasonType);

        Assert.Null(await ReadAsync("SF"));
        Assert.Empty(_espn.RequestedPaths);
    }

    [Fact]
    public async Task With_no_ESPN_league_configured_it_is_not_offered()
    {
        Assert.Null(await Source().GetAsync("SF", "RB", CancellationToken.None));
        Assert.Empty(_espn.RequestedPaths);
    }

    [Theory]
    [InlineData(SchedulePath)]
    [InlineData(RatingsPath)]
    [InlineData("state")]
    public async Task A_failed_read_is_unknown(string read)
    {
        if (read == "state")
            _sleeper.Fail("v1/state/nfl", HttpStatusCode.InternalServerError);
        else
            _espn.AddJson(read, "{}", HttpStatusCode.InternalServerError);

        Assert.Equal(Unknown(DefenseRankReason.ReadFailed), await ReadAsync("SF"));
    }

    [Theory]
    [InlineData(99)] // an opponent the schedule does not list
    [InlineData(7)] // a listed opponent the ratings leave out
    public async Task A_payload_without_the_opponent_is_unknown(int opponentId)
    {
        _espn.AddJson(SchedulePath, Schedule(sfOpponent: opponentId));

        Assert.Equal(Unknown(DefenseRankReason.ReadFailed), await ReadAsync("SF"));
    }

    [Fact]
    public async Task A_read_that_times_out_is_unknown()
    {
        _espn.AddResponder(RatingsPath, _ => throw new TaskCanceledException("Timed out."));

        Assert.Equal(Unknown(DefenseRankReason.ReadFailed), await ReadAsync("SF"));
    }

    [Fact]
    public async Task A_read_the_caller_cancels_propagates()
    {
        using var cts = new CancellationTokenSource();
        _espn.AddResponder(RatingsPath, _ =>
        {
            cts.Cancel();
            throw new OperationCanceledException(cts.Token);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Source("42").GetAsync("SF", "RB", cts.Token)
        );
    }

    [Fact]
    public async Task One_ratings_read_serves_This_week_and_the_next_matchup()
    {
        await _ranks.GetAsync(2026, "42", CancellationToken.None);
        await ReadAsync("SF");
        await ReadAsync("KC", "WR");

        Assert.Single(_espn.RequestedPaths, p => p == RatingsPath);
    }

    private static string Schedule(bool week13ToBeDecided = false, int sfOpponent = Dal)
    {
        (int Week, DateTimeOffset At, int Home, int Away)[] games =
        [
            (13, Week13, sfOpponent, Sf),
            (13, Week13, 28, 30),
            (14, Week14, Kc, Dal),
            (15, Week15, Kc, Sf),
        ];
        (int Id, string Abbrev, int Bye)[] teams =
        [
            (Dal, "Dal", 15),
            (Kc, "KC", 13),
            (Sf, "SF", 14),
            (28, "Wsh", 14),
            (30, "Jax", 14),
            (7, "Den", 14),
        ];
        return JsonSerializer.Serialize(
            new
            {
                settings = new
                {
                    proTeams = teams.Select(t => new
                    {
                        id = t.Id,
                        abbrev = t.Abbrev,
                        byeWeek = t.Bye,
                        proGamesByScoringPeriod = games
                            .Where(g => g.Home == t.Id || g.Away == t.Id)
                            .ToDictionary(
                                g => g.Week.ToString(CultureInfo.InvariantCulture),
                                g =>
                                    new[]
                                    {
                                        new
                                        {
                                            date = g.At.ToUnixTimeMilliseconds(),
                                            startTimeTBD = week13ToBeDecided && g.Week == 13,
                                            homeProTeamId = g.Home,
                                            awayProTeamId = g.Away,
                                            scoringPeriodId = g.Week,
                                        },
                                    }
                            ),
                    }),
                },
            }
        );
    }

    private static string Ratings() =>
        JsonSerializer.Serialize(
            new
            {
                positionAgainstOpponent = new
                {
                    positionalRatings = new[] { 1, 2, 3, 4, 5, 16 }.ToDictionary(
                        position => position.ToString(CultureInfo.InvariantCulture),
                        position => new
                        {
                            average = 20.5,
                            ratingsByOpponent = new[] { Dal, Kc, Sf, 28, 30 }.ToDictionary(
                                id => id.ToString(CultureInfo.InvariantCulture),
                                id => new { average = 10.5, rank = id + position }
                            ),
                        }
                    ),
                },
            }
        );
}
