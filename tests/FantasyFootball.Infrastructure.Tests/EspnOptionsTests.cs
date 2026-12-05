using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Tests;

public sealed class EspnOptionsTests
{
    [Theory]
    [InlineData(2027, 1, 1, 2026)] // January: the playoffs of the season that started last year
    [InlineData(2027, 2, 28, 2026)] // February: still last year's season
    [InlineData(2027, 3, 1, 2027)] // March: the cutoff month starts the new year's season
    [InlineData(2026, 9, 10, 2026)] // regular season
    [InlineData(2026, 12, 31, 2026)]
    public void DefaultSeason_MapsDateToSeasonInProgress(int year, int month, int day, int season)
    {
        var utcNow = new DateTime(year, month, day, 12, 0, 0, DateTimeKind.Utc);

        Assert.Equal(season, EspnOptions.DefaultSeason(utcNow));
    }

    [Fact]
    public void Season_WhenConfigured_WinsOverDefault()
    {
        var options = Bind(new Dictionary<string, string?> { ["Espn:Season"] = "2019" });

        Assert.Equal(2019, options.Season);
    }

    [Fact]
    public void Season_WhenNotConfigured_IsTheDefaultSeasonForToday()
    {
        var options = Bind(new Dictionary<string, string?> { ["Espn:Enabled"] = "true" });

        Assert.Equal(EspnOptions.DefaultSeason(DateTime.UtcNow), options.Season);
    }

    // Binds the "Espn" section the way Program.cs does.
    private static EspnOptions Bind(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.Configure<EspnOptions>(configuration.GetSection("Espn"));
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<EspnOptions>>().Value;
    }
}
