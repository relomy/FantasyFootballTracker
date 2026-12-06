using FantasyFootball.Infrastructure.Caching;
using static FantasyFootball.Infrastructure.Tests.Sleeper.SleeperFixture;

namespace FantasyFootball.Infrastructure.Tests.Caching;

public sealed class TtlCacheTests
{
    private readonly SettableClock _clock = new();
    private readonly TtlCache<string> _cache;
    private int _loads;

    public TtlCacheTests() => _cache = new TtlCache<string>(_clock);

    private Task<string> Load()
    {
        _loads++;
        return Task.FromResult($"load {_loads}");
    }

    [Fact]
    public void An_entry_lives_for_its_lifetime_and_no_longer()
    {
        _cache.Set("k", "v", TimeSpan.FromMinutes(5));

        _clock.Now += TimeSpan.FromMinutes(5) - TimeSpan.FromTicks(1);
        Assert.True(_cache.TryGet("k", out var hit));
        Assert.Equal("v", hit);

        _clock.Now += TimeSpan.FromTicks(1);
        Assert.False(_cache.TryGet("k", out _));
    }

    [Fact]
    public async Task A_live_entry_is_not_loaded_again()
    {
        await _cache.GetOrLoadAsync("k", Load, TimeSpan.FromMinutes(1));
        var second = await _cache.GetOrLoadAsync("k", Load, TimeSpan.FromMinutes(1));

        Assert.Equal("load 1", second);
        Assert.Equal(1, _loads);
    }

    [Fact]
    public async Task A_failed_load_stores_nothing()
    {
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            _cache.GetOrLoadAsync(
                "k",
                () => Task.FromException<string>(new HttpRequestException()),
                TimeSpan.FromMinutes(1)
            )
        );

        Assert.False(_cache.TryGet("k", out _));
        Assert.Equal("load 1", await _cache.GetOrLoadAsync("k", Load, TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public async Task The_lifetime_can_be_chosen_from_the_loaded_value()
    {
        static TimeSpan LifetimeOf(string value) =>
            value == "load 1" ? TimeSpan.FromMinutes(1) : TimeSpan.FromHours(1);

        await _cache.GetOrLoadAsync("k", Load, LifetimeOf);
        _clock.Now += TimeSpan.FromMinutes(1);
        await _cache.GetOrLoadAsync("k", Load, LifetimeOf);
        _clock.Now += TimeSpan.FromMinutes(59);
        var kept = await _cache.GetOrLoadAsync("k", Load, LifetimeOf);

        Assert.Equal("load 2", kept);
        Assert.Equal(2, _loads);
    }
}
