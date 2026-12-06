using FantasyFootball.Application.Ownership;

namespace FantasyFootball.Application.Tests.Ownership;

// The game-started signal asks ESPN first and Sleeper's schedule only about the rest.
public sealed class FallbackGameStartedSignalTests
{
    [Fact]
    public async Task The_fallback_is_asked_only_about_players_the_primary_left_unknown()
    {
        var primary = new Fixed(new() { ["a"] = GameStart.Started, ["b"] = GameStart.NotStarted });
        var fallback = new Fixed(new() { ["c"] = GameStart.Started, ["a"] = GameStart.NotStarted });

        var started = await new FallbackGameStartedSignal(primary, fallback).HasStartedAsync([
            "a",
            "b",
            "c",
            "d",
        ]);

        Assert.Equal(["c", "d"], fallback.Asked);
        Assert.Equal(GameStart.Started, started["a"]);
        Assert.Equal(GameStart.NotStarted, started["b"]);
        Assert.Equal(GameStart.Started, started["c"]);
        Assert.Equal(GameStart.Unknown, started["d"]); // neither could tell
    }

    [Fact]
    public async Task When_the_primary_answers_everyone_the_fallback_is_not_asked()
    {
        var primary = new Fixed(new() { ["a"] = GameStart.NotStarted });
        var fallback = new Fixed([]);

        await new FallbackGameStartedSignal(primary, fallback).HasStartedAsync(["a"]);

        Assert.Null(fallback.Asked);
    }

    private sealed class Fixed(Dictionary<string, GameStart> answers) : IGameStartedSignal
    {
        public List<string>? Asked { get; private set; }

        public Task<IReadOnlyDictionary<string, GameStart>> HasStartedAsync(
            IReadOnlyCollection<string> playerIds,
            CancellationToken ct = default
        )
        {
            Asked = [.. playerIds];
            return Task.FromResult<IReadOnlyDictionary<string, GameStart>>(
                playerIds.ToDictionary(id => id, id => answers.GetValueOrDefault(id))
            );
        }
    }
}
