using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FantasyFootball.Application.Abstractions; // IFantasyProvider, DTOs
using FantasyFootball.Application.Dtos;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// ESPN provider (stub): returns minimal league metadata and empty rosters/waivers.
/// This is intentionally "no scraping" per guardrails; later we can swap in a real client.
/// </summary>
public sealed class EspnProvider(ILogger<EspnProvider> logger) : IFantasyProvider
{
    public string ProviderName => "espn";

    public Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(leagueId))
            return Task.FromResult<LeagueDto?>(null);

        logger.LogInformation("Returning stub ESPN league metadata for {LeagueId}", leagueId);
        return Task.FromResult<LeagueDto?>(
            new LeagueDto(
                LeagueId: leagueId,
                Name: $"ESPN {leagueId} (stub)",
                Season: 2025,
                Platform: ProviderName,
                Sport: "NFL"
            )
        );
    }

    public Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct)
    {
        logger.LogInformation("ESPNSupport stub: returning empty rosters for {LeagueId}", leagueId);
        return Task.FromResult(
            new RosterDto(LeagueId: leagueId, Teams: Array.Empty<TeamWithPlayersDto>())
        );
    }

    public Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
        string leagueId,
        CancellationToken ct
    )
    {
        logger.LogInformation("ESPNSupport stub: returning empty waivers for {LeagueId}", leagueId);
        return Task.FromResult<IReadOnlyList<WaiverEntryDto>>(Array.Empty<WaiverEntryDto>());
    }
}
