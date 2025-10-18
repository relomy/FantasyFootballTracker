using System.Diagnostics;
using System.Diagnostics.Metrics;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.Espn;

public sealed class EspnProvider(
    IEspnClient client,
    IOptions<EspnOptions> options,
    IPlayerIdCrosswalk crosswalk, // ESPN -> internal (Sleeper is source of truth)
    IPlayerResolver resolver, // internal -> PlayerDto (from Sleeper snapshot)
    ILogger<EspnProvider> logger
) : IFantasyProvider
{
    private readonly EspnOptions _opts = options.Value;

    // -------- metrics --------
    private static readonly Meter Meter = new("FantasyFootball.Espn", "1.0.0");
    private static readonly Counter<long> CrosswalkHit = Meter.CreateCounter<long>(
        "mapping.crosswalk.hit"
    );
    private static readonly Counter<long> CrosswalkMiss = Meter.CreateCounter<long>(
        "mapping.crosswalk.miss"
    );
    private static readonly Counter<long> FallbackHit = Meter.CreateCounter<long>(
        "mapping.fallback.hit"
    );
    private static readonly Counter<long> FallbackMiss = Meter.CreateCounter<long>(
        "mapping.fallback.miss"
    );
    private static readonly Counter<long> DuplicatesSuppressed = Meter.CreateCounter<long>(
        "mapping.duplicates.suppressed"
    );
    private static readonly Counter<long> FallbackLearned = Meter.CreateCounter<long>(
        "mapping.fallback.learned"
    );
    private static readonly Counter<long> Unmapped = Meter.CreateCounter<long>("mapping.unmapped");

    public async Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default)
    {
        EspnLeague? raw = null;
        try
        {
            raw = await client.GetLeagueAsync(_opts.Season, leagueId, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "ESPN GetLeagueAsync failed for {LeagueId}", leagueId);
        }

        return new LeagueDto(
            LeagueId: leagueId,
            Name: raw?.Name ?? $"ESPN {leagueId}",
            Season: raw?.SeasonId ?? _opts.Season,
            Platform: "espn",
            Sport: "nfl"
        );
    }

    public async Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default)
    {
        IReadOnlyList<EspnTeamRoster> teams = Array.Empty<EspnTeamRoster>();
        try
        {
            teams = await client.GetRostersAsync(_opts.Season, leagueId, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "ESPN GetRostersAsync failed for {LeagueId}", leagueId);
        }

        var mappedTeams = new List<TeamWithPlayersDto>(teams.Count);

        foreach (var t in teams)
        {
            var seenInternalIds = new HashSet<string>(StringComparer.Ordinal);
            var players = new List<PlayerDto>(t.Players.Count);

            // ---- per-team summary counters ----
            int totalPlayers = t.Players.Count;
            int crosswalkMapped = 0;
            int fallbackMapped = 0;
            int duplicatesSuppressedLocal = 0;
            int unmapped = 0;
            int learned = 0;

            foreach (var p in t.Players)
            {
                // set up common metric tags
                var tags = new TagList
                {
                    { "leagueId", leagueId },
                    { "teamId", t.TeamId ?? string.Empty },
                    { "pos", p.Position ?? "UNK" },
                    { "team", p.ProTeam ?? "FA" },
                };

                // 1) try crosswalk: ESPN id -> internal id
                var internalId = crosswalk.MapEspnToInternal(p.EspnId);

                PlayerDto? dto = null;

                // 2) resolve: internal id -> PlayerDto
                if (internalId is not null)
                {
                    dto = resolver.ResolveByInternalId(internalId);

                    if (dto is not null)
                    {
                        CrosswalkHit.Add(1, tags);
                        crosswalkMapped++;

                        logger.LogInformation(
                            "[CROSSWALK] mapped ESPN({EspnId}) '{Name}' -> internal '{InternalId}' "
                                + "[ESPN {EPos}/{ETeam}] => [Sleeper {SPos}/{STeam}]",
                            p.EspnId,
                            p.FullName,
                            dto.PlayerId,
                            p.Position,
                            p.ProTeam,
                            dto.Position,
                            dto.NflTeam
                        );

                        // Optional: highlight differences to help spot drift in your catalog/crosswalk
                        if (
                            !string.Equals(
                                p.Position,
                                dto.Position,
                                StringComparison.OrdinalIgnoreCase
                            )
                            || !string.Equals(
                                p.ProTeam,
                                dto.NflTeam,
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            logger.LogDebug(
                                "[CROSSWALK] metadata mismatch for ESPN({EspnId}) '{Name}': "
                                    + "ESPN {EPos}/{ETeam} vs Sleeper {SPos}/{STeam}",
                                p.EspnId,
                                p.FullName,
                                p.Position,
                                p.ProTeam,
                                dto.Position,
                                dto.NflTeam
                            );
                        }
                    }
                }
                else if (!string.IsNullOrWhiteSpace(p.FullName))
                {
                    // 3) fallback: resolver does name + (position, pro team) matching via ranker
                    try
                    {
                        dto = await resolver
                            .ResolveByNameAndMeta(p.FullName, p.Position, p.ProTeam, ct)
                            .ConfigureAwait(false);

                        if (dto is not null)
                        {
                            FallbackHit.Add(1, tags);
                            fallbackMapped++;

                            logger.LogInformation(
                                "fallback matched ESPN({EspnId}) '{Name}' -> internal '{InternalId}' [{Pos}/{Team}]",
                                p.EspnId,
                                p.FullName,
                                dto.PlayerId,
                                p.Position,
                                p.ProTeam
                            );

                            if (crosswalk.TryLearnEspnToInternal(p.EspnId, dto.PlayerId))
                            {
                                FallbackLearned.Add(1, tags);
                                learned++;
                                logger.LogDebug(
                                    "learned crosswalk mapping ESPN({EspnId}) -> internal '{InternalId}'",
                                    p.EspnId,
                                    dto.PlayerId
                                );
                            }
                        }
                        else
                        {
                            FallbackMiss.Add(1, tags);

                            logger.LogInformation(
                                "no match for ESPN({EspnId}) '{Name}' [{Pos}/{Team}]",
                                p.EspnId,
                                p.FullName,
                                p.Position,
                                p.ProTeam
                            );
                        }
                    }
                    catch (Exception ex)
                    {
                        // Count as fallback miss as well; still log the exception.
                        FallbackMiss.Add(1, tags);

                        logger.LogWarning(
                            ex,
                            "fallback resolver failed for '{Name}' (ESPN id {EspnId})",
                            p.FullName,
                            p.EspnId
                        );
                    }
                }
                else
                {
                    // No crosswalk id and no name to try fallback on
                    CrosswalkMiss.Add(1, tags);
                    FallbackMiss.Add(1, tags);
                }

                // 4) add if found and not a duplicate within team
                if (dto is not null)
                {
                    if (seenInternalIds.Add(dto.PlayerId))
                    {
                        players.Add(dto);
                    }
                    else
                    {
                        // Duplicate within same team payload
                        DuplicatesSuppressed.Add(1, tags);
                        duplicatesSuppressedLocal++;
                    }
                }
                else
                {
                    // Neither crosswalk nor fallback produced a mapping.
                    Unmapped.Add(1, tags);
                    unmapped++;
                }
            }

            var teamDto = new TeamDto(
                TeamId: t.TeamId ?? string.Empty,
                Name: string.IsNullOrWhiteSpace(t.TeamName)
                    ? $"Team {t.TeamId ?? "?"}"
                    : t.TeamName!,
                Owner: t.Owner ?? string.Empty
            );

            mappedTeams.Add(new TeamWithPlayersDto(teamDto, players));

            // ---- one-line per-team summary ----
            // Example: ESPN team t1 (Alpha): total=15 mapped=13 (crosswalk=10, fallback=3, learned=2) dup=1 unmapped=2
            logger.LogInformation(
                "ESPN team {TeamId} ({TeamName}): total={Total} mapped={Mapped} (crosswalk={Crosswalk}, fallback={Fallback}, learned={Learned}) dup={Dup} unmapped={Unmapped}",
                t.TeamId,
                string.IsNullOrWhiteSpace(t.TeamName) ? "(unnamed)" : t.TeamName,
                totalPlayers,
                crosswalkMapped + fallbackMapped,
                crosswalkMapped,
                fallbackMapped,
                learned,
                duplicatesSuppressedLocal,
                unmapped
            );
        }

        return new RosterDto(LeagueId: leagueId, Teams: mappedTeams);
    }

    private static string GetWaiverStatus(EspnWaiverStatus status) =>
        status switch
        {
            EspnWaiverStatus.Pending => "pending",
            EspnWaiverStatus.Executed => "executed",
            EspnWaiverStatus.Failed => "failed",
            EspnWaiverStatus.Cancelled => "canceled",
            EspnWaiverStatus.Unknown => "unknown",
            _ => "what",
        };

    public async Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
        string leagueId,
        CancellationToken ct = default
    )
    {
        IReadOnlyList<EspnWaiver> raw = Array.Empty<EspnWaiver>();
        EspnLeagueWebsite? site = null;

        try
        {
            raw = await client.GetWaiversAsync(_opts.Season, leagueId, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "ESPN GetWaiversAsync failed for {LeagueId}", leagueId);
            return Array.Empty<WaiverEntryDto>();
        }

        try
        {
            site = await client
                .GetLeagueWebsiteAsync(_opts.Season, leagueId, ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "ESPN GetLeagueWebsiteAsync (for waivers meta) failed for {LeagueId}",
                leagueId
            );
        }

        // Build lookups for team/owner metadata
        var swidToMember = (site?.Members ?? Array.Empty<EspnMember>())
            .Where(m => !string.IsNullOrWhiteSpace(m.Id))
            .GroupBy(m => m.Id!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var teamMeta = (site?.Teams ?? Array.Empty<EspnTeamStub>()).ToDictionary(
            t => t.Id.ToString(),
            t =>
            {
                var abbrev = string.IsNullOrWhiteSpace(t.Abbrev) ? $"Team {t.Id}" : t.Abbrev!;
                var firstOwnerSwid = (t.Owners ?? Array.Empty<string>()).FirstOrDefault();
                string? ownerName = null;

                if (
                    !string.IsNullOrWhiteSpace(firstOwnerSwid)
                    && swidToMember.TryGetValue(firstOwnerSwid, out var mem)
                )
                {
                    // Build full owner name or fallback to display name
                    ownerName = !string.IsNullOrWhiteSpace(mem.LastName)
                        ? $"{mem.FirstName} {mem.LastName}"
                        : mem.DisplayName;
                }

                return (Abbrev: abbrev, OwnerSwid: firstOwnerSwid, OwnerName: ownerName);
            },
            StringComparer.Ordinal
        );

        var result = new List<WaiverEntryDto>(raw.Count);

        foreach (var w in raw)
        {
            // Map ESPN status → normalized
            var status = GetWaiverStatus(w.Status);

            PlayerDto? dto = null;

            // 1) Crosswalk path
            if (!string.IsNullOrWhiteSpace(w.EspnId))
            {
                var internalId = crosswalk.MapEspnToInternal(w.EspnId);
                if (!string.IsNullOrWhiteSpace(internalId))
                {
                    dto = resolver.ResolveByInternalId(internalId);
                }
            }

            // 2) Fallback resolver
            if (dto is null && !string.IsNullOrWhiteSpace(w.FullName))
            {
                try
                {
                    dto = await resolver
                        .ResolveByNameAndMeta(w.FullName!, w.Position, w.ProTeam, ct)
                        .ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(
                        ex,
                        "waiver fallback resolver failed for '{Name}' (ESPN id {EspnId})",
                        w.FullName,
                        w.EspnId
                    );
                }
            }

            if (dto is null)
            {
                // Could optionally create a minimal placeholder PlayerDto instead of skipping.
                continue;
            }

            // 3) Lookup "AddedBy" team + owner
            string? addedByTeamId = w.ToTeamId;
            string? addedByTeamName = null;
            string? addedByOwnerId = null;
            string? addedByOwnerName = null;

            if (
                !string.IsNullOrWhiteSpace(addedByTeamId)
                && teamMeta.TryGetValue(addedByTeamId!, out var meta)
            )
            {
                addedByTeamName = meta.Abbrev;
                addedByOwnerId = meta.OwnerSwid;
                addedByOwnerName = meta.OwnerName;
            }

            // 4) Create DTO
            result.Add(
                new WaiverEntryDto(
                    Player: dto,
                    Status: status,
                    AddedByTeamId: addedByTeamId,
                    AddedByTeamName: addedByTeamName,
                    AddedByOwnerId: addedByOwnerId,
                    AddedByOwnerName: addedByOwnerName,
                    BidAmount: w.Type == EspnWaiverType.FAAB ? (decimal?)w.Bid : null
                )
            );
        }

        return result;
    }
}
