using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Providers.FantasyFootballers;
using FantasyFootball.Infrastructure.Providers.FantasyPros;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FantasyFootball.Api.Tests;

public sealed class ExternalApisConfigurationTests
{
    [Theory]
    [InlineData(ExternalApiUrls.Sleeper)]
    [InlineData(ExternalApiUrls.EspnReads)]
    [InlineData(ExternalApiUrls.FantasyPros)]
    [InlineData(ExternalApiUrls.FantasyFootballersWaivers)]
    public void The_shipped_appsettings_holds_every_external_api_key(string key)
    {
        using var factory = new ApiTestFactory();
        var configuration = factory.Services.GetRequiredService<IConfiguration>();

        Assert.NotNull(ExternalApiUrls.Require(configuration, key));
    }

    [Fact]
    public void Each_vendor_client_reads_its_configured_base_address()
    {
        using var baseFactory = new ApiTestFactory { EspnEnabled = true };
        using var factory = baseFactory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ExternalApis:EspnReadsBaseUrl", "https://espn.test/");
            b.UseSetting("ExternalApis:FantasyProsBaseUrl", "https://fp.test/");
        });
        var clients = factory.Services.GetRequiredService<IHttpClientFactory>();

        Assert.Equal(new Uri("https://espn.test/"), clients.CreateClient("espn").BaseAddress);
        Assert.Equal(
            new Uri("https://espn.test/"),
            clients.CreateClient(EspnPlayerIndex.ClientName).BaseAddress
        );
        Assert.Equal(
            new Uri("https://espn.test/"),
            clients.CreateClient(EspnProTeamScheduleReader.ClientName).BaseAddress
        );
        Assert.Equal(
            new Uri("https://fp.test/"),
            clients.CreateClient(FantasyProsFeed.ClientName).BaseAddress
        );
    }
}
