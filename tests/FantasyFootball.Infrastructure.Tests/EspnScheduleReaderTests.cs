using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Tests.Http;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests;

public sealed class EspnScheduleReaderTests : IDisposable
{
    private const string League = "apis/v3/games/ffl/seasons/2025/segments/0/leagues/123";
    private readonly StubHttpMessageHandler _stub = new();
    private readonly HttpClient _http;
    private readonly EspnScheduleReader _reader;

    public EspnScheduleReaderTests()
    {
        _http = new HttpClient(_stub, disposeHandler: false)
        {
            BaseAddress = new Uri("https://lm-api-reads.fantasy.espn.com/"),
        };
        _reader = new EspnScheduleReader(new FakeFactory(_http));
    }

    public void Dispose()
    {
        _http.Dispose();
        _stub.Dispose();
    }

    // Fixtures/espn-mmatchup.json: a real ?view=mMatchup capture (periods 14 and 15), keeping the
    // status and schedule; per-team roster blobs and stat maps were dropped, the mapper never reads
    // them. Period 15 has two byes (teams 9 and 8: a home side with no away key).
    [Fact]
    public async Task Read_Reads_The_Period_And_Each_Pairing_Including_A_Bye()
    {
        _stub.AddJson(
            $"{League}?view=mMatchup&view=mMatchupScore",
            await File.ReadAllTextAsync(
                Path.Combine(AppContext.BaseDirectory, "Fixtures", "espn-mmatchup.json")
            )
        );

        var schedule = await _reader.ReadAsync(2025, "123", CancellationToken.None);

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
    public async Task Read_Keeps_Each_Sides_Points_And_The_Winner_And_Nulls_What_Is_Malformed()
    {
        _stub.AddJson(
            $"{League}?view=mMatchup&view=mMatchupScore",
            """
            { "schedule": [
              { "matchupPeriodId": 16, "winner": "UNDECIDED",
                "home": { "teamId": 1, "totalPoints": 0, "totalPointsLive": 81.52 },
                "away": { "teamId": 2, "totalPoints": "12", "totalPointsLive": null } },
              { "matchupPeriodId": 15, "winner": 3, "home": { "teamId": 3, "totalPoints": 101.5 } }
            ] }
            """
        );

        var schedule = await _reader.ReadAsync(2025, "123", CancellationToken.None);

        var (live, bye) = (schedule.Entries[0], schedule.Entries[1]);
        Assert.Equal(new EspnSidePoints(0, 81.52m), live.HomePoints);
        Assert.Equal(new EspnSidePoints(null, null), live.AwayPoints);
        Assert.Equal("UNDECIDED", live.Winner);
        Assert.Equal(new EspnSidePoints(101.5m, null), bye.HomePoints);
        Assert.Null(bye.Winner);
    }

    [Fact]
    public async Task Read_Leaves_The_Period_Null_When_Status_Names_None()
    {
        _stub.AddJson($"{League}?view=mMatchup&view=mMatchupScore", """{ "schedule": [] }""");

        var schedule = await _reader.ReadAsync(2025, "123", CancellationToken.None);

        Assert.Null(schedule.CurrentMatchupPeriod);
        Assert.Empty(schedule.Entries);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "schedule": null }""")]
    [InlineData("""{ "schedule": {} }""")]
    public async Task Read_Throws_When_The_Schedule_Array_Is_Missing_Or_Malformed(string json)
    {
        // A payload without a schedule is not a season with no pairings (docs/adr/0004).
        _stub.AddJson($"{League}?view=mMatchup&view=mMatchupScore", json);

        await Assert.ThrowsAsync<JsonException>(() =>
            _reader.ReadAsync(2025, "123", CancellationToken.None)
        );
    }
}
