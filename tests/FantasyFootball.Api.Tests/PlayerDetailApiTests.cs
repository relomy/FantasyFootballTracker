using System.Net;
using System.Net.Http.Json;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;

namespace FantasyFootball.Api.Tests;

public class PlayerDetailApiTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    public PlayerDetailApiTests(ApiTestFactory factory) => _factory = factory;

    [Fact]
    public async Task GetPlayer_KnownId_Returns200_WithTier1Fields()
    {
        var client = _factory.CreateClient();

        var res = await client.GetAsync("/api/players/p1");
        res.EnsureSuccessStatusCode();

        var detail = await res.Content.ReadFromJsonAsync<PlayerDetail>();
        Assert.NotNull(detail);
        Assert.Equal("p1", detail.PlayerId);
        Assert.Equal("Player One", detail.FullName);
        Assert.Equal("RB", detail.Position);
        Assert.Equal("SF", detail.NflTeam);
        Assert.Equal("Q", detail.InjuryStatus); // the normalized code, not Sleeper's raw string
        Assert.Equal(27, detail.Age);
        Assert.Equal(5, detail.YearsExperience);
        // The default test host has no ESPN schedule to read (ByeWeekApiTests covers the rest).
        Assert.Equal(Checked<int?, ByeReason>.Unknown(ByeReason.ReadFailed), detail.ByeWeek);
    }

    [Fact]
    public async Task GetPlayer_MissingTier1Fields_ReturnsNulls()
    {
        var client = _factory.CreateClient();

        var detail = await client.GetFromJsonAsync<PlayerDetail>("/api/players/p2");

        Assert.NotNull(detail);
        Assert.Equal("p2", detail.PlayerId);
        Assert.Null(detail.InjuryStatus);
        Assert.Null(detail.Age);
        Assert.Null(detail.YearsExperience);
    }

    [Fact]
    public async Task GetPlayer_UnknownId_Returns404()
    {
        var client = _factory.CreateClient();

        var res = await client.GetAsync("/api/players/nope-not-here");

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        var contentType = res.Content.Headers.ContentType?.MediaType ?? "";
        Assert.Contains("json", contentType);
    }

    [Fact]
    public async Task GetPlayer_InvalidId_Returns400()
    {
        var client = _factory.CreateClient();

        // space is outside the allowed id charset → validator throws → 400
        var res = await client.GetAsync("/api/players/%20");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
