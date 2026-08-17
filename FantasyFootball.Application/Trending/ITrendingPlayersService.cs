namespace FantasyFootball.Application.Trending;

public interface ITrendingPlayersService
{
    Task<TrendingPlayersDto> GetAsync(
        TrendingQuery query,
        CancellationToken ct = default
    );
}
