using System.Net.Http.Json;
using FantasyFootball.Application.Dtos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace FantasyFootball.Api.Tests;

public class LeaguesApiTests
{
    // Override the configured Leagues with a deterministic set:
    //  - two "sleeper" leagues (the FakeResolver enriches these via GetLeagueAsync)
    //  - one "espn" league (the FakeResolver rejects "espn", exercising graceful degrade)
    private static (
        ApiTestFactory BaseFactory,
        WebApplicationFactory<Program> Factory
    ) FactoryWithLeagues()
    {
        var baseFactory = new ApiTestFactory();
        var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureAppConfiguration(
                (_, cfg) =>
                    cfg.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["Leagues:sleeper:0"] = "L1",
                            ["Leagues:sleeper:1"] = "L2",
                            ["Leagues:espn:0"] = "E1",
                        }
                    )
            )
        );
        return (baseFactory, factory);
    }

    [Fact]
    public async Task GetLeagues_host_league_ids_replace_the_configured_list_of_that_provider()
    {
        using var baseFactory = new ApiTestFactory();
        using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureAppConfiguration(
                (_, cfg) =>
                    cfg.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["Leagues:sleeper:0"] = "J1",
                            ["Leagues:sleeper:1"] = "J2",
                            ["Leagues:sleeper:2"] = "J3",
                            ["Leagues:espn:0"] = "JE1",
                            ["LEAGUE_IDS_SLEEPER"] = "H1, H2",
                        }
                    )
            )
        );
        var client = factory.CreateClient();

        var leagues = await client.GetFromJsonAsync<List<ConfiguredLeagueDto>>("/api/leagues");

        Assert.NotNull(leagues);
        Assert.Equal(
            ["espn:JE1", "sleeper:H1", "sleeper:H2"],
            leagues.Select(l => $"{l.Provider}:{l.LeagueId}").Order()
        );
    }

    [Fact]
    public async Task GetLeagues_returns_configured_set_enriched()
    {
        var (baseFactory, factory) = FactoryWithLeagues();
        using var ownedBaseFactory = baseFactory;
        using var ownedFactory = factory;
        var client = factory.CreateClient();

        var leagues = await client.GetFromJsonAsync<List<ConfiguredLeagueDto>>("/api/leagues");

        Assert.NotNull(leagues);
        Assert.Equal(3, leagues.Count);

        var sleeper = leagues.Where(l => l.Provider == "sleeper").ToList();
        Assert.Equal(2, sleeper.Count);
        Assert.All(sleeper, l =>
        {
            Assert.Equal("Test League", l.Name);
            Assert.Equal(2025, l.Season);
        });
        Assert.Contains(sleeper, l => l.LeagueId == "L1");
        Assert.Contains(sleeper, l => l.LeagueId == "L2");
    }

    [Fact]
    public async Task GetLeagues_degrades_gracefully_when_provider_lookup_fails()
    {
        var (baseFactory, factory) = FactoryWithLeagues();
        using var ownedBaseFactory = baseFactory;
        using var ownedFactory = factory;
        var client = factory.CreateClient();

        var leagues = await client.GetFromJsonAsync<List<ConfiguredLeagueDto>>("/api/leagues");

        Assert.NotNull(leagues);

        // The "espn" league can't be resolved (FakeResolver rejects it), but the one
        // bad league must not blank the response: it stays listed, degraded.
        var espn = Assert.Single(leagues, l => l.Provider == "espn");
        Assert.Equal("E1", espn.LeagueId);
        Assert.Equal("E1", espn.Name); // falls back to the id
        Assert.Null(espn.Season); // no season available
    }

    [Fact]
    public async Task GetLeagues_keeps_a_league_whose_enabled_provider_fails()
    {
        var (baseFactory, factory) = FactoryWithLeagues();
        using var ownedBaseFactory = baseFactory;
        using var ownedFactory = factory;
        baseFactory.SleeperProvider.FailingLeagueReads.Add("L1");
        var client = factory.CreateClient();

        var leagues = await client.GetFromJsonAsync<List<ConfiguredLeagueDto>>("/api/leagues");

        Assert.NotNull(leagues);
        var failing = Assert.Single(leagues, l => l.LeagueId == "L1");
        Assert.Null(failing.Season);
    }
}
