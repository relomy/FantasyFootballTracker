using System.Text.Json;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Identity;

/// <summary>
/// Sources the caller's owner identity token per provider from the appropriate configuration:
/// Sleeper from the configured <c>MyTeams.sleeper</c> value, ESPN from the existing
/// <c>Espn.Swid</c> credential. See docs/adr/0005 for why the two providers differ.
///
/// A numeric Sleeper value is a <c>user_id</c> and is used as-is. Anything else is a handle,
/// resolved once via Sleeper's <c>GET /v1/user/{handle}</c> and cached. A failed or not-found lookup
/// is logged, reads as no identity and is remembered for <see cref="RetryAfter"/> (so one bad request
/// does not lookup per league and team), then retried. The client is created per lookup from the
/// factory, so this singleton holds no pooled HttpClient.
/// </summary>
public sealed class MyTeamIdentity(
    IOptions<MyTeamsOptions> myTeams,
    IOptions<EspnOptions> espn,
    IHttpClientFactory httpFactory,
    ILoggerFactory loggerFactory,
    TimeProvider clock
) : IMyTeamIdentity
{
    /// <summary>How long a failed or not-found handle lookup is remembered before retrying.</summary>
    public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(5);

    private readonly ILogger<MyTeamIdentity> logger = loggerFactory.CreateLogger<MyTeamIdentity>();

    // No lookup before this instant (UTC ticks): set by a failed or not-found lookup.
    private long _retryNotBeforeTicks;

    // Only a successful lookup lands here; the cached value is the resolved user_id.
    private string? _resolvedSleeperUserId;

    // Read .Value lazily: this seam is always registered, but ESPN options are only meaningfully
    // configured when ESPN is enabled, so we avoid binding them until actually asked.
    public async Task<string?> GetIdentityTokenAsync(
        string provider,
        CancellationToken ct = default
    )
    {
        var key = provider?.Trim().ToLowerInvariant();
        return key switch
        {
            "sleeper" => await ResolveSleeperAsync(Normalize(myTeams.Value.Sleeper), ct),
            "espn" => Normalize(espn.Value.Swid),
            _ => null,
        };
    }

    private async Task<string?> ResolveSleeperAsync(string? configured, CancellationToken ct)
    {
        if (configured is null || configured.All(char.IsAsciiDigit))
            return configured;

        if (Volatile.Read(ref _resolvedSleeperUserId) is { } cached)
            return cached;

        if (clock.GetUtcNow().UtcTicks < Volatile.Read(ref _retryNotBeforeTicks))
            return null;

        try
        {
            var sleeper = new SleeperApiClient(
                httpFactory.CreateClient("Sleeper"),
                loggerFactory.CreateLogger<SleeperApiClient>()
            );
            var userId = await sleeper.GetUserIdAsync(configured, ct);
            if (userId is null)
            {
                logger.LogWarning(
                    "Sleeper user lookup for the configured MyTeams handle found no user; ownership reads neutrally."
                );
                Volatile.Write(ref _retryNotBeforeTicks, (clock.GetUtcNow() + RetryAfter).UtcTicks);
                return null;
            }

            Volatile.Write(ref _resolvedSleeperUserId, userId);
            return userId;
        }
        catch (Exception ex)
            when (ex is HttpRequestException or JsonException
                || (ex is OperationCanceledException && !ct.IsCancellationRequested)
            )
        {
            logger.LogWarning(
                ex,
                "Sleeper user lookup for the configured MyTeams handle failed; will retry."
            );
            Volatile.Write(ref _retryNotBeforeTicks, (clock.GetUtcNow() + RetryAfter).UtcTicks);
            return null;
        }
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
