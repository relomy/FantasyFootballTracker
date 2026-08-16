using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Identity;

/// <summary>
/// Sources the caller's owner identity token per provider from the appropriate configuration:
/// Sleeper from the configured <c>MyTeams.sleeper</c> value, ESPN from the existing
/// <c>Espn.Swid</c> credential. See docs/adr/0003 for why the two providers differ.
/// </summary>
public sealed class MyTeamIdentity(IOptions<MyTeamsOptions> myTeams, IOptions<EspnOptions> espn)
    : IMyTeamIdentity
{
    // Read .Value lazily: this seam is always registered, but ESPN options are only meaningfully
    // configured when ESPN is enabled, so we avoid binding them until actually asked.
    public string? GetIdentityToken(string provider)
    {
        var key = provider?.Trim().ToLowerInvariant();
        return key switch
        {
            "sleeper" => Normalize(myTeams.Value.Sleeper),
            "espn" => Normalize(espn.Value.Swid),
            _ => null,
        };
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
