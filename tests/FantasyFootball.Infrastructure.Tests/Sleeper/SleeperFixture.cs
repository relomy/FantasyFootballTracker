using System.Net;
using System.Text.Json;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace FantasyFootball.Infrastructure.Tests.Sleeper;

/// <summary>
/// A stubbed Sleeper (NFL state, league L1, its transaction rounds, the NFL schedule) behind the
/// real client, reader and process-wide cache, on a clock the test sets. Times are written in
/// Pacific (<see cref="Pt"/>); expected instants are written in UTC, so they pin the time zone.
/// The schedule is <see cref="Weeks12To14"/> until a test serves another.
/// </summary>
internal sealed class SleeperFixture : IDisposable
{
    public const string League = "L1";

    /// <summary>
    /// Weeks 12-14 of 2026 for five teams. KC plays Sundays; DET Thursdays; MIA Mondays; LAR has
    /// a bye in week 12 and NE in week 13.
    /// </summary>
    public const string Weeks12To14 = """
        [
          { "status":"complete", "date":"2026-11-26", "home":"DET", "away":"CHI", "week":12, "game_id":"1" },
          { "status":"complete", "date":"2026-11-29", "home":"KC", "away":"NE", "week":12, "game_id":"2" },
          { "status":"complete", "date":"2026-11-30", "home":"MIA", "away":"NYJ", "week":12, "game_id":"3" },
          { "status":"complete", "date":"2026-12-03", "home":"DET", "away":"GB", "week":13, "game_id":"4" },
          { "status":"pre_game", "date":"2026-12-06", "home":"KC", "away":"LAR", "week":13, "game_id":"5" },
          { "status":"pre_game", "date":"2026-12-07", "home":"MIA", "away":"BUF", "week":13, "game_id":"6" },
          { "status":"pre_game", "date":"2026-12-13", "home":"NE", "away":"KC", "week":14, "game_id":"7" }
        ]
        """;

    private const string Schedule = "schedule/nfl/regular/2026";

    private static readonly TimeZoneInfo Pacific = TimeZoneInfo.FindSystemTimeZoneById(
        "America/Los_Angeles"
    );

    private readonly HttpClient _http;

    public SleeperFixture()
    {
        _http = new HttpClient(Stub, disposeHandler: false)
        {
            BaseAddress = new Uri("https://api.sleeper.app/"),
        };
        Api = new SleeperApiClient(_http, NullLogger<SleeperApiClient>.Instance);
        Cache = new SleeperCache(Clock);
        Reader = new SleeperLeagueReader(Api, Cache, NullLogger<SleeperLeagueReader>.Instance);
        ServeState();
        Stub.AddJson(Schedule, Weeks12To14);
    }

    public StubHttpMessageHandler Stub { get; } = new();
    public SettableClock Clock { get; } = new();
    public SleeperApiClient Api { get; }
    public SleeperCache Cache { get; }
    public SleeperLeagueReader Reader { get; }
    public FakeGameStartedSignal Games { get; } = new();

    /// <summary>Each player's NFL team in the Sleeper catalog.</summary>
    public Dictionary<string, string> Teams { get; } =
        new()
        {
            ["p"] = "KC",
            ["a"] = "KC",
            ["b"] = "KC",
        };

    public SleeperWaiverStatusLookup Lookup() => LookupWith(_ => Games);

    /// <summary>A lookup whose game lock reads Sleeper's schedule, sharing this fixture's reader.</summary>
    public SleeperWaiverStatusLookup LookupOnSleeperSchedule() =>
        LookupWith(catalog => new SleeperScheduleGameStartedSignal(
            Reader,
            catalog,
            NullLogger<SleeperScheduleGameStartedSignal>.Instance
        ));

    /// <summary>A lookup whose game lock comes from the signal <paramref name="games"/> builds over the catalog.</summary>
    public SleeperWaiverStatusLookup LookupWith(Func<TeamCatalog, IGameStartedSignal> games)
    {
        var catalog = new TeamCatalog(Teams);
        return new(
            Reader,
            games(catalog),
            catalog,
            Clock,
            NullLogger<SleeperWaiverStatusLookup>.Instance
        );
    }

    public void FailSchedule(HttpStatusCode status) => Fail(Schedule, status);

    /// <summary>The schedule request times out as HttpClient reports it: a cancellation nobody asked for.</summary>
    public void TimeOutSchedule() =>
        Stub.AddResponder(
            Schedule,
            _ => throw new TaskCanceledException("Timed out.", new TimeoutException())
        );

    /// <summary>Pacific wall-clock time in 2026 (DST as Pacific keeps it), as an instant.</summary>
    public static DateTimeOffset Pt(int month, int day, int hour, int minute = 0)
    {
        var local = new DateTime(2026, month, day, hour, minute, 0, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, Pacific), TimeSpan.Zero);
    }

    public static DateTimeOffset Utc(int month, int day, int hour, int minute = 0) =>
        new(2026, month, day, hour, minute, 0, TimeSpan.Zero);

    public void ServeState(string seasonType = "regular", int week = 13) =>
        Stub.AddJson(
            "v1/state/nfl",
            JsonSerializer.Serialize(
                new
                {
                    season_type = seasonType,
                    week,
                    leg = week,
                    season = "2026",
                    league_season = "2026",
                }
            )
        );

    /// <summary>Serves L1 with these waiver settings (null leaves the field out).</summary>
    public void ServeLeague(
        int? daily,
        int? mask = 0,
        int? hour = 0,
        int? clearDays = 2,
        int? weeklyDay = 2
    ) =>
        Stub.AddJson(
            $"v1/league/{League}",
            JsonSerializer.Serialize(
                new
                {
                    league_id = League,
                    name = "Test",
                    season = 2026,
                    sport = "nfl",
                    settings = new Dictionary<string, int?>
                    {
                        ["waiver_type"] = 2,
                        ["waiver_clear_days"] = clearDays,
                        ["waiver_day_of_week"] = weeklyDay,
                        ["daily_waivers"] = daily,
                        ["daily_waivers_hour"] = hour,
                        ["daily_waivers_days"] = mask,
                    }
                        .Where(kv => kv.Value is not null)
                        .ToDictionary(kv => kv.Key, kv => kv.Value),
                }
            )
        );

    /// <summary>Serves a transaction round of L1; every other round is empty.</summary>
    public void ServeRound(int leg, params Move[] moves) =>
        Stub.AddJson(
            $"v1/league/{League}/transactions/{leg}",
            JsonSerializer.Serialize(moves.Select(m => m.ToJson(leg)))
        );

    public void ServeEmptyRounds(params int[] legs)
    {
        foreach (var leg in legs)
            ServeRound(leg);
    }

    public void Fail(string path, HttpStatusCode status) => Stub.AddJson(path, "{}", status);

    public int Requests(string path) => Stub.RequestedPaths.Count(p => p == path);

    public void Dispose()
    {
        _http.Dispose();
        Stub.Dispose();
    }

    /// <summary>One completed transaction: who it adds and drops, keyed player → roster.</summary>
    internal sealed record Move(
        string Type,
        DateTimeOffset At,
        Dictionary<string, int>? Adds = null,
        Dictionary<string, int>? Drops = null,
        string Status = "complete"
    )
    {
        public static Move Drop(string player, int roster, DateTimeOffset at) =>
            new("free_agent", at, Drops: new() { [player] = roster });

        public static Move FreeAgentAdd(string player, int roster, DateTimeOffset at) =>
            new("free_agent", at, Adds: new() { [player] = roster });

        public static Move Claim(string player, int roster, DateTimeOffset at) =>
            new("waiver", at, Adds: new() { [player] = roster });

        public object ToJson(int leg) =>
            new
            {
                type = Type,
                status = Status,
                leg,
                adds = Adds,
                drops = Drops,
                roster_ids = Array.Empty<int>(),
                created = At.ToUnixTimeMilliseconds(),
                status_updated = At.ToUnixTimeMilliseconds(),
            };
    }

    internal sealed class SettableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = Utc(12, 5, 20);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    internal sealed class FakeGameStartedSignal : IGameStartedSignal
    {
        public Dictionary<string, GameStart> Answers { get; } = new(StringComparer.Ordinal);
        public int Calls { get; private set; }

        public Task<IReadOnlyDictionary<string, GameStart>> HasStartedAsync(
            IReadOnlyCollection<string> playerIds,
            CancellationToken ct = default
        )
        {
            Calls++;
            return Task.FromResult<IReadOnlyDictionary<string, GameStart>>(
                playerIds.ToDictionary(id => id, id => Answers.GetValueOrDefault(id))
            );
        }
    }

    /// <summary>A catalog of players with an NFL team each.</summary>
    internal sealed class TeamCatalog(Dictionary<string, string> teamByPlayer) : IPlayersCatalog
    {
        public Task<PlayersSnapshot> GetSnapshotAsync(CancellationToken ct = default) =>
            Task.FromResult(
                new PlayersSnapshot(
                    teamByPlayer.ToDictionary(
                        kv => kv.Key,
                        kv => new PlayerDetail(kv.Key, kv.Key, "WR", kv.Value)
                    )
                )
            );

        public Task<PlayerDetail?> GetPlayerAsync(
            string playerId,
            CancellationToken ct = default
        ) => throw new NotSupportedException();

        public Task WarmAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task<PlayersCatalogStatus> GetStatusAsync(CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PlayerLite>> SearchByNameAsync(
            string query,
            int limit = 10,
            CancellationToken ct = default
        ) => throw new NotSupportedException();
    }
}
