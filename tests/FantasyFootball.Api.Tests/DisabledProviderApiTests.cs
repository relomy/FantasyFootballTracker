using System.Net;
using System.Net.Http.Json;
using FantasyFootball.Application.Dtos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace FantasyFootball.Api.Tests;

/// <summary>ESPN disabled, ESPN leagues still configured, the real <c>ProviderResolver</c> in use.</summary>
public class DisabledProviderApiTests
{
    private static HttpClient ClientWithEspnLeague(out IDisposable owner)
    {
        var baseFactory = new ApiTestFactory { EspnEnabled = false, UseRealResolver = true };
        var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureAppConfiguration(
                (_, cfg) =>
                    cfg.AddInMemoryCollection(
                        new Dictionary<string, string?> { ["Leagues:espn:0"] = "E1234" }
                    )
            )
        );
        owner = new Owner(baseFactory, factory);
        return factory.CreateClient();
    }

    private sealed class Owner(params IDisposable[] items) : IDisposable
    {
        public void Dispose()
        {
            foreach (var item in items)
            {
                item.Dispose();
            }
        }
    }

    [Fact]
    public async Task GetLeagues_leaves_out_leagues_of_a_disabled_provider()
    {
        var client = ClientWithEspnLeague(out var owner);
        using var _ = owner;

        var leagues = await client.GetFromJsonAsync<List<ConfiguredLeagueDto>>("/api/leagues");

        Assert.NotNull(leagues);
        Assert.DoesNotContain(leagues, l => l.Provider == "espn");
    }

    // Holds before and after the fix: ownership already left these leagues out.
    [Fact]
    public async Task Ownership_leaves_out_leagues_of_a_disabled_provider()
    {
        var client = ClientWithEspnLeague(out var owner);
        using var _ = owner;

        var response = await client.GetAsync("/api/players/4046/ownership");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("E1234", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("/roster")]
    [InlineData("/waivers")]
    [InlineData("/activity")]
    [InlineData("/matchup?teamId=1")]
    public async Task League_routes_answer_400_for_a_disabled_provider(string suffix)
    {
        var client = ClientWithEspnLeague(out var owner);
        using var _ = owner;

        var response = await client.GetAsync($"/api/leagues/espn/E1234{suffix}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("not enabled", await response.Content.ReadAsStringAsync());
    }
}
