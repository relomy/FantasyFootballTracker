using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Api.Tests;

public class ActivityApiTests
{
    private static readonly ActivityEntryDto Entry = new(
        "t1",
        DateTimeOffset.FromUnixTimeMilliseconds(1700000000000),
        ActivityTypes.FreeAgentAdd,
        ActivityStatuses.Complete,
        [
            new ActivityMoveDto(
                ActivityMoveKinds.Add,
                new PlayerDto("p1", "Player One", "RB", "SF"),
                "r1",
                "Team 1"
            ),
        ]
    );

    [Fact]
    public async Task GetActivity_Returns_The_Providers_Feed_For_Two_Weeks_By_Default()
    {
        using var factory = new ApiTestFactory();
        factory.SleeperProvider.Activity.Add(Entry);

        var res = await factory
            .CreateClient()
            .GetAsync("/api/leagues/sleeper/demo-league/activity");

        res.EnsureSuccessStatusCode();
        var feed = await res.Content.ReadFromJsonAsync<List<ActivityEntryDto>>(
            // The wire carries enums (the player's roster slot) as strings.
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
            }
        );
        Assert.Equal("t1", Assert.Single(feed!).Id);
        Assert.Equal(2, factory.SleeperProvider.LastActivityWeeksRequested);
    }

    [Fact]
    public async Task GetActivity_Passes_The_Weeks_Query_Through()
    {
        using var factory = new ApiTestFactory();

        var res = await factory
            .CreateClient()
            .GetAsync("/api/leagues/sleeper/demo-league/activity?weeks=3");

        res.EnsureSuccessStatusCode();
        Assert.Equal(3, factory.SleeperProvider.LastActivityWeeksRequested);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("5")]
    public async Task GetActivity_Rejects_A_Weeks_Value_Outside_One_To_Four(string weeks)
    {
        using var factory = new ApiTestFactory();

        var res = await factory
            .CreateClient()
            .GetAsync($"/api/leagues/sleeper/demo-league/activity?weeks={weeks}");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task GetActivity_Returns_502_When_The_Provider_Read_Fails()
    {
        using var factory = new ApiTestFactory();
        factory.SleeperProvider.FailingLeagues.Add("L-down");

        var res = await factory.CreateClient().GetAsync("/api/leagues/sleeper/L-down/activity");

        Assert.Equal(HttpStatusCode.BadGateway, res.StatusCode);
    }

    [Fact]
    public async Task GetActivity_Returns_An_Empty_List_For_A_League_With_No_Activity()
    {
        using var factory = new ApiTestFactory();

        var res = await factory
            .CreateClient()
            .GetAsync("/api/leagues/sleeper/demo-league/activity");

        res.EnsureSuccessStatusCode();
        Assert.Empty((await res.Content.ReadFromJsonAsync<List<ActivityEntryDto>>())!);
    }
}
