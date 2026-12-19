using System.Net;
using System.Text.Json;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Tests;

// ESPN's whole player list (id, name, position, pro team), read once a day, so a transaction's
// bare player id can be named. It degrades to "unknown" when the read fails.
public sealed class EspnPlayerIndexTests : IDisposable
{
    private const string Path = "apis/v3/games/ffl/seasons/2026/players?view=players_wl";

    private const string Players = """
        [
          { "id": 2222, "fullName": "Bob Catcher", "defaultPositionId": 3, "proTeamId": 14 },
          { "id": -16012, "fullName": "Alpha D/ST", "defaultPositionId": 16, "proTeamId": 12 }
        ]
        """;

    private readonly StubHttpMessageHandler _stub = new();
    private readonly HttpClient _http;
    private readonly EspnPlayerPoolFixture.ManualClock _clock = new();
    private readonly EspnPlayerIndex _index;

    public EspnPlayerIndexTests()
    {
        _http = new HttpClient(_stub, disposeHandler: false)
        {
            BaseAddress = new Uri("https://lm-api-reads.fantasy.espn.com/"),
        };
        _stub.AddJson(Path, Players);
        _index = new(
            new FakeFactory(_http),
            Options.Create(
                new EspnOptions
                {
                    Season = 2026,
                    EspnS2 = "",
                    Swid = "",
                }
            ),
            _clock,
            NullLogger<EspnPlayerIndex>.Instance
        );
    }

    public void Dispose()
    {
        _http.Dispose();
        _stub.Dispose();
    }

    private int Reads => _stub.RequestedPaths.Count;

    [Fact]
    public async Task A_player_is_found_by_ESPN_id_with_name_position_and_pro_team()
    {
        var found = await _index.FindAsync("2222", CancellationToken.None);
        var defense = await _index.FindAsync("-16012", CancellationToken.None);

        Assert.Equal(new EspnPlayerRef("2222", "Bob Catcher", "WR", "LAR"), found);
        Assert.Equal(new EspnPlayerRef("-16012", "Alpha D/ST", "DST", "KC"), defense);
    }

    [Fact]
    public async Task An_id_the_list_does_not_hold_is_unknown()
    {
        Assert.Null(await _index.FindAsync("9", CancellationToken.None));
    }

    [Fact]
    public async Task The_read_asks_for_every_player_not_a_league_view()
    {
        await _index.FindAsync("2222", CancellationToken.None);

        var filter = JsonDocument.Parse(Assert.Single(_stub.FantasyFilters)).RootElement;
        Assert.True(filter.TryGetProperty("players", out _));
    }

    [Fact]
    public async Task The_list_is_read_once_and_kept_for_a_day()
    {
        await _index.FindAsync("2222", CancellationToken.None);
        await _index.FindAsync("-16012", CancellationToken.None);
        _clock.Advance(TimeSpan.FromHours(23));
        await _index.FindAsync("2222", CancellationToken.None);
        Assert.Equal(1, Reads);

        _clock.Advance(TimeSpan.FromHours(2));
        await _index.FindAsync("2222", CancellationToken.None);
        Assert.Equal(2, Reads);
    }

    [Fact]
    public async Task A_failed_read_leaves_players_unknown_and_is_not_retried_for_a_moment()
    {
        _stub.AddJson(Path, "{}", HttpStatusCode.InternalServerError);

        Assert.Null(await _index.FindAsync("2222", CancellationToken.None));
        Assert.Null(await _index.FindAsync("2222", CancellationToken.None));
        Assert.Equal(1, Reads);

        _stub.AddJson(Path, Players);
        _clock.Advance(EspnPlayerIndex.FailureFor);
        Assert.NotNull(await _index.FindAsync("2222", CancellationToken.None));
        Assert.Equal(2, Reads);
    }

    [Fact]
    public async Task A_callers_own_cancellation_propagates_and_is_not_remembered_for_the_next_caller()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _index.FindAsync("2222", cts.Token)
        );

        Assert.NotNull(await _index.FindAsync("2222", CancellationToken.None));
    }
}
