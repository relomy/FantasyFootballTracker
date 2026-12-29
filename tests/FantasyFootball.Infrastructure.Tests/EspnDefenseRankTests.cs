using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Tests.Http;
using FantasyFootball.Infrastructure.Tests.Sleeper;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Tests;

// Defense ranks (#383) through IFantasyProvider. Week 13 of 2026 is current: SF plays at DAL, WSH
// plays JAX and KC is on bye. A defense's rank is its pro team id plus the position's offset.
public sealed class EspnDefenseRankTests : IDisposable
{
    private const string SchedulePath = "apis/v3/games/ffl/seasons/2026?view=proTeamSchedules_wl";
    private const string RatingsPath =
        "apis/v3/games/ffl/seasons/2026/segments/0/leagues/42?view=kona_player_info";

    private static readonly (int Id, string Abbrev)[] Teams =
    [
        (6, "Dal"),
        (12, "KC"),
        (25, "SF"),
        (28, "Wsh"),
        (30, "Jax"),
    ];

    private readonly SleeperFixture _sleeper = new();
    private readonly StubHttpMessageHandler _espn = new();
    private readonly HttpClient _http;
    private readonly EspnDefenseRankCache _cache;

    public EspnDefenseRankTests()
    {
        _http = new HttpClient(_espn, disposeHandler: false)
        {
            BaseAddress = new Uri("https://lm-api-reads.fantasy.espn.com/"),
        };
        _cache = new EspnDefenseRankCache(_sleeper.Clock);
        _espn.AddJson(SchedulePath, Schedule());
        _espn.AddJson(RatingsPath, Ratings());
    }

    public void Dispose()
    {
        _http.Dispose();
        _espn.Dispose();
        _sleeper.Dispose();
    }

    private EspnProvider Provider()
    {
        var factory = new FakeFactory(_http);
        return new(
            null!, // only the ranks read is under test
            null!,
            Options.Create(
                new EspnOptions
                {
                    Season = 2026,
                    EspnS2 = "",
                    Swid = "",
                }
            ),
            null!,
            null!,
            null!,
            new EspnDefenseRankReader(
                factory,
                _cache,
                _sleeper.Reader,
                new EspnProTeamScheduleReader(factory, _sleeper.Clock)
            ),
            null!,
            NullLogger<EspnProvider>.Instance
        );
    }

    private Task<DefenseRanks> ReadAsync() => Provider().GetDefenseRanksAsync("42");

    private static Checked<OpponentDefense?, DefenseRankReason> Ranked(string team, int rank) =>
        Checked<OpponentDefense?, DefenseRankReason>.Of(
            new OpponentDefense(team, rank, PointsAllowed: 10.5, AveragePointsAllowed: 20.5)
        );

    private static Checked<OpponentDefense?, DefenseRankReason> Nothing { get; } =
        Checked<OpponentDefense?, DefenseRankReason>.Of(null);

    [Theory]
    [InlineData("SF", "QB", "DAL", 7)]
    [InlineData("SF", "RB", "DAL", 8)]
    [InlineData("SF", "WR", "DAL", 9)]
    [InlineData("SF", "TE", "DAL", 10)]
    [InlineData("SF", "K", "DAL", 11)]
    [InlineData("SF", "DEF", "DAL", 22)]
    [InlineData("sf", "DST", "DAL", 22)]
    [InlineData("SF", "D/ST", "DAL", 22)]
    [InlineData("DAL", "RB", "SF", 27)]
    [InlineData("WAS", "RB", "JAX", 32)]
    [InlineData("WSH", "RB", "JAX", 32)]
    [InlineData("JAX", "RB", "WAS", 30)]
    [InlineData("JAC", "RB", "WAS", 30)]
    public async Task A_player_has_this_weeks_opponent_and_its_rank_at_the_position(
        string team,
        string position,
        string opponent,
        int rank
    )
    {
        var ranks = await ReadAsync();

        Assert.Equal(Ranked(opponent, rank), ranks.Against(team, position));
    }

    [Theory]
    [InlineData("KC", "RB")] // bye
    [InlineData("FA", "RB")]
    [InlineData("", "RB")]
    [InlineData(null, "RB")]
    [InlineData("SF", "LB")] // a position ESPN does not rank
    public async Task A_bye_no_team_or_an_unranked_position_is_a_known_nothing(
        string? team,
        string position
    )
    {
        var ranks = await ReadAsync();

        Assert.Equal(Nothing, ranks.Against(team, position));
    }

    [Fact]
    public async Task A_team_the_schedule_does_not_list_is_unknown()
    {
        var ranks = await ReadAsync();

        Assert.Equal(
            Checked<OpponentDefense?, DefenseRankReason>.Unknown(DefenseRankReason.TeamUnmatched),
            ranks.Against("ZZZ", "RB")
        );
    }

    [Theory]
    [InlineData("pre")]
    [InlineData("off")]
    public async Task Outside_the_regular_season_no_ranks_are_offered_or_read(string seasonType)
    {
        _sleeper.ServeState(seasonType);

        var ranks = await ReadAsync();

        Assert.Same(DefenseRanks.NotOffered, ranks);
        Assert.Empty(_espn.RequestedPaths);
    }

    [Fact]
    public async Task The_ratings_read_asks_for_one_player_sorted()
    {
        await ReadAsync();

        // ESPN answers 400 to a limit without a sort.
        var filter = Assert.Single(_espn.FantasyFilters);
        Assert.Contains("\"limit\":1", filter, StringComparison.Ordinal);
        Assert.Contains(
            "\"sortPercOwned\":{\"sortPriority\":1,\"sortAsc\":false}",
            filter,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task Ratings_are_read_once_an_hour()
    {
        await ReadAsync();
        _sleeper.Clock.Now += TimeSpan.FromMinutes(59);
        await ReadAsync();

        Assert.Single(_espn.RequestedPaths, p => p == RatingsPath);

        _sleeper.Clock.Now += TimeSpan.FromMinutes(2);
        await ReadAsync();

        Assert.Equal(2, _espn.RequestedPaths.Count(p => p == RatingsPath));
    }

    [Fact]
    public async Task A_failed_ratings_read_throws_and_is_remembered_for_a_minute()
    {
        _espn.AddJson(RatingsPath, "{}", HttpStatusCode.InternalServerError);

        await Assert.ThrowsAsync<HttpRequestException>(ReadAsync);
        _espn.AddJson(RatingsPath, Ratings());
        await Assert.ThrowsAsync<HttpRequestException>(ReadAsync);

        _sleeper.Clock.Now += TimeSpan.FromSeconds(61);
        Assert.Equal(Ranked("DAL", 8), (await ReadAsync()).Against("SF", "RB"));
    }

    [Theory]
    [InlineData("""{ "players": [] }""")]
    [InlineData("""{ "positionAgainstOpponent": { "positionalRatings": {} } }""")]
    public async Task A_payload_without_every_ratings_table_throws(string payload)
    {
        _espn.AddJson(RatingsPath, payload);

        await Assert.ThrowsAsync<JsonException>(ReadAsync);
    }

    [Fact]
    public async Task A_read_that_times_out_is_a_failure_not_a_cancellation()
    {
        _espn.AddResponder(RatingsPath, _ => throw new TaskCanceledException("Timed out."));

        await Assert.ThrowsAsync<TimeoutException>(ReadAsync);
    }

    [Fact]
    public async Task A_read_the_caller_cancels_propagates_and_is_not_remembered()
    {
        using var cts = new CancellationTokenSource();
        _espn.AddResponder(RatingsPath, _ =>
        {
            cts.Cancel();
            throw new OperationCanceledException(cts.Token);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Provider().GetDefenseRanksAsync("42", cts.Token)
        );

        _espn.AddResponder(RatingsPath, _ =>
            new(HttpStatusCode.OK)
            {
                Content = new StringContent(Ratings(), Encoding.UTF8, "application/json"),
            }
        );
        Assert.Equal(Ranked("DAL", 8), (await ReadAsync()).Against("SF", "RB"));
    }

    private static string Schedule()
    {
        (int Home, int Away)[] games = [(6, 25), (28, 30)];
        return JsonSerializer.Serialize(
            new
            {
                settings = new
                {
                    proTeams = Teams.Select(t => new
                    {
                        id = t.Id,
                        abbrev = t.Abbrev,
                        byeWeek = t.Id == 12 ? 13 : 5,
                        proGamesByScoringPeriod = new Dictionary<string, object>
                        {
                            ["13"] = games
                                .Where(g => g.Home == t.Id || g.Away == t.Id)
                                .Select(g => new
                                {
                                    date = 0L,
                                    homeProTeamId = g.Home,
                                    awayProTeamId = g.Away,
                                    scoringPeriodId = 13,
                                }),
                        },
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
                            ratingsByOpponent = Teams.ToDictionary(
                                t => t.Id.ToString(CultureInfo.InvariantCulture),
                                t => new { average = 10.5, rank = t.Id + position }
                            ),
                        }
                    ),
                },
            }
        );
}
