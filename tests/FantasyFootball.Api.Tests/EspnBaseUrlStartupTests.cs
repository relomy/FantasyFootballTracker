using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FantasyFootball.Api.Tests;

public sealed class EspnBaseUrlStartupTests
{
    [Fact]
    public void An_enabled_espn_provider_fails_the_host_start_when_its_base_url_is_missing()
    {
        using var baseFactory = new ApiTestFactory { EspnEnabled = true };
        using var factory = baseFactory.WithWebHostBuilder(b =>
            b.UseSetting("ExternalApis:EspnReadsBaseUrl", "")
        );

        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains("ExternalApis:EspnReadsBaseUrl", ex.ToString());
    }
}
