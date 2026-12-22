using FantasyFootball.Infrastructure.Players;
using Microsoft.Extensions.DependencyInjection;

namespace FantasyFootball.Api.Tests;

// The app's own player catalog over the stubbed Sleeper players payload, where p1 carries a
// sportradar_id and the HOU defense, like every team defense, carries none.
public sealed class SportradarIdMappingApiTests
{
    [Fact]
    public async Task A_sportradar_id_maps_to_its_canonical_player()
    {
        await using var factory = new ApiTestFactory();
        var catalog = factory.Services.GetRequiredService<SleeperPlayersCatalog>();
        var loaded = await catalog.GetLoadedAsync();

        Assert.True(
            loaded.TryMapSportradarToInternal(
                "00000000-0000-4000-8000-00000000000a",
                out var playerId
            )
        );
        var player = await catalog.GetPlayerAsync(playerId);
        Assert.Equal("Player One", player?.FullName);
    }

    [Fact]
    public async Task Players_without_a_sportradar_id_are_not_in_the_index()
    {
        await using var factory = new ApiTestFactory();
        var catalog = factory.Services.GetRequiredService<SleeperPlayersCatalog>();
        var loaded = await catalog.GetLoadedAsync();

        Assert.False(loaded.TryMapSportradarToInternal("", out _));
    }
}
