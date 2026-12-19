using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;

namespace FantasyFootball.Infrastructure.Tests;

public class ExternalApiUrlsTests
{
    private static IConfiguration Config(string? value) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(
                value is null
                    ? []
                    : new Dictionary<string, string?> { ["ExternalApis:SleeperBaseUrl"] = value }
            )
            .Build();

    [Fact]
    public void Require_returns_the_configured_absolute_url()
    {
        var uri = ExternalApiUrls.Require(
            Config("https://example.test/base/"),
            ExternalApiUrls.Sleeper
        );

        Assert.Equal("https://example.test/base/", uri.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a url")]
    [InlineData("localhost:8080")]
    [InlineData("/etc/passwd")]
    [InlineData("ftp://example.test/")]
    [InlineData("https://example.test/base")]
    public void Require_names_the_key_when_the_url_is_missing_or_invalid(string? value)
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            ExternalApiUrls.Require(Config(value), ExternalApiUrls.Sleeper)
        );

        Assert.Contains("ExternalApis:SleeperBaseUrl", ex.Message);
    }
}
