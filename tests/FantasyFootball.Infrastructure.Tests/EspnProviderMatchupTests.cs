using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Infrastructure.Tests;

// GetMatchupAsync: the viewer's pairing in the league's current matchup period.
public sealed partial class EspnProviderTests
{
    private sealed partial class FakeEspnClient
    {
        public EspnSchedule? Served { get; init; }
        public Exception? ScheduleFailure { get; init; }

        public Task<EspnSchedule> GetScheduleAsync(
            int season,
            string leagueId,
            CancellationToken ct
        )
        {
            if (ScheduleFailure is not null)
                return Task.FromException<EspnSchedule>(ScheduleFailure);
            return Served is not null ? Task.FromResult(Served) : throw new NotSupportedException();
        }
    }

    private static EspnSchedule Schedule(
        int? period,
        params (int Period, int Home, int? Away)[] e
    ) =>
        new()
        {
            CurrentMatchupPeriod = period,
            Entries = e.Select(x => new EspnScheduleEntry
                {
                    MatchupPeriodId = x.Period,
                    HomeTeamId = x.Home,
                    AwayTeamId = x.Away,
                })
                .ToList(),
        };

    private static EspnProvider MatchupProvider(EspnSchedule schedule)
    {
        var client = new FakeEspnClient(
            rosters:
            [
                new EspnTeamRoster
                {
                    TeamId = "3",
                    TeamName = "Gamma",
                    Owner = "Cara",
                    OwnerSwids = ["{SWID-3}"],
                    Players = { Roster("111", 0), Roster("222", 20), Roster("333", 2) },
                },
                new EspnTeamRoster { TeamId = "1", TeamName = "Alpha" },
            ]
        )
        {
            Served = schedule,
        };
        var mapper = new FakeMapper(
            new()
            {
                ["111"] = Hit("pA", "Alice Runner"),
                ["222"] = Hit("pB", "Bob Bench"),
                ["333"] = Hit("pC", "Cy Catcher"),
            }
        );
        return CreateProvider(client: client, mapper: mapper);
    }

    [Theory]
    [InlineData("1", "3")] // home side of period 15
    [InlineData("3", "1")] // away side
    public async Task GetMatchup_Returns_The_Team_Paired_In_The_Current_Period(
        string teamId,
        string opponentId
    )
    {
        var p = MatchupProvider(Schedule(15, (14, 1, 2), (15, 1, 3)));

        var matchup = await p.GetMatchupAsync("12345", teamId);

        Assert.Equal(15, matchup.Week);
        Assert.Equal(opponentId, matchup.Opponent?.TeamId);
    }

    [Fact]
    public async Task GetMatchup_Carries_The_Opponents_Name_Owner_And_Starters_Only()
    {
        var p = MatchupProvider(Schedule(15, (15, 1, 3)));

        var matchup = await p.GetMatchupAsync("12345", "1");

        Assert.Equal(new TeamDto("3", "Gamma", "Cara"), matchup.Opponent);
        Assert.Empty(matchup.Opponent!.OwnerIdentityTokens);
        Assert.Equal(["pA", "pC"], matchup.Starters.Select(s => s.PlayerId));
    }

    [Theory]
    [InlineData("5")] // on a bye in period 15: a home side with no away side
    [InlineData("9")] // no entry at all
    [InlineData("t1")] // not an ESPN team id
    public async Task GetMatchup_Has_No_Opponent_On_A_Bye_Or_Without_An_Entry(string teamId)
    {
        var p = MatchupProvider(Schedule(15, (15, 5, null), (15, 1, 3)));

        var matchup = await p.GetMatchupAsync("12345", teamId);

        Assert.Equal(15, matchup.Week);
        Assert.Null(matchup.Opponent);
    }

    [Fact]
    public async Task GetMatchup_Has_No_Opponent_When_The_Opponent_Is_Not_On_A_Roster()
    {
        var p = MatchupProvider(Schedule(15, (15, 1, 8)));

        Assert.Null((await p.GetMatchupAsync("12345", "1")).Opponent);
    }

    [Fact]
    public async Task GetMatchup_Has_No_Week_Without_A_Current_Matchup_Period()
    {
        var p = MatchupProvider(Schedule(null, (15, 1, 3)));

        Assert.Equal(MatchupDto.None(), await p.GetMatchupAsync("12345", "1"));
    }

    [Fact]
    public async Task GetMatchup_Throws_ProviderUnavailable_When_The_Schedule_Fails()
    {
        var cause = new HttpRequestException("ESPN down");
        var p = CreateProvider(client: new FakeEspnClient { ScheduleFailure = cause });

        var ex = await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            p.GetMatchupAsync("12345", "1")
        );
        Assert.Same(cause, ex.InnerException);
    }
}
