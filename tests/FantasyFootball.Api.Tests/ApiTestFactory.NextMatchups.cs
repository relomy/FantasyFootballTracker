using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;
using Microsoft.Extensions.DependencyInjection;

namespace FantasyFootball.Api.Tests;

public sealed partial class ApiTestFactory
{
    /// <summary>Replaces the registered next-matchup source when set.</summary>
    public FakeNextMatchups? NextMatchups { get; init; }

    private void ConfigureNextMatchupStub(IServiceCollection services)
    {
        if (NextMatchups is not null)
            services.AddSingleton<INextMatchupSource>(NextMatchups);
    }

    /// <summary>Answers every team and position alike, and records what was asked.</summary>
    public sealed class FakeNextMatchups(Checked<NextMatchup?, DefenseRankReason>? answer)
        : INextMatchupSource
    {
        public List<(string? Team, string? Position)> Asked { get; } = [];

        public Task<Checked<NextMatchup?, DefenseRankReason>?> GetAsync(
            string? nflTeam,
            string? position,
            CancellationToken ct
        )
        {
            Asked.Add((nflTeam, position));
            return Task.FromResult(answer);
        }
    }
}
