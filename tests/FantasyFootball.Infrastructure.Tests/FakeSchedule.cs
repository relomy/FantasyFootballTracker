using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Infrastructure.Tests;

/// <summary>An <see cref="IEspnScheduleReader"/> serving one schedule or one failure; unset means unused.</summary>
internal sealed class FakeSchedule(EspnSchedule? served = null, Exception? failure = null)
    : IEspnScheduleReader
{
    public Task<EspnSchedule> ReadAsync(int season, string leagueId, CancellationToken ct)
    {
        if (failure is not null)
            return Task.FromException<EspnSchedule>(failure);
        return served is not null ? Task.FromResult(served) : throw new NotSupportedException();
    }
}
