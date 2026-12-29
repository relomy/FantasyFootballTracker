using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Infrastructure.Tests;

/// <summary>An <see cref="IEspnPlayoffReader"/> for tests that never read the playoffs.</summary>
internal sealed class UnusedPlayoffs : IEspnPlayoffReader
{
    public Task<EspnPlayoffSeason?> ReadAsync(int season, string leagueId, CancellationToken ct) =>
        throw new NotSupportedException();
}
