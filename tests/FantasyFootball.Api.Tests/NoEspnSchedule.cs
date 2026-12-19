using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Api.Tests;

/// <summary>An ESPN schedule reader for tests that never read a schedule.</summary>
internal sealed class NoEspnSchedule : IEspnScheduleReader
{
    public Task<EspnSchedule> ReadAsync(int season, string leagueId, CancellationToken ct) =>
        throw new NotSupportedException();
}
