using System.Diagnostics;
using System.Diagnostics.Metrics;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// The one place the ESPN player-mapping protocol lives. Orchestrates the crosswalk and resolver
/// seams; never re-implements name matching or the players catalog. Emits the per-player mapping
/// counters so observability does not depend on each caller re-implementing it.
/// </summary>
public sealed class EspnPlayerMapper(
    IPlayerIdCrosswalk crosswalk, // ESPN -> internal (Sleeper is source of truth)
    IPlayerResolver resolver, // internal -> PlayerDto (from Sleeper snapshot)
    ILogger<EspnPlayerMapper> logger
) : IEspnPlayerMapper
{
    // -------- metrics (tagged with pos/team only; the mapper does not know team boundaries) --------
    private static readonly Meter Meter = new("FantasyFootball.Espn", "1.0.0");
    private static readonly Counter<long> CrosswalkHitCounter = Meter.CreateCounter<long>(
        "mapping.crosswalk.hit"
    );
    private static readonly Counter<long> CrosswalkMissCounter = Meter.CreateCounter<long>(
        "mapping.crosswalk.miss"
    );
    private static readonly Counter<long> FallbackHitCounter = Meter.CreateCounter<long>(
        "mapping.fallback.hit"
    );
    private static readonly Counter<long> FallbackMissCounter = Meter.CreateCounter<long>(
        "mapping.fallback.miss"
    );
    private static readonly Counter<long> FallbackLearnedCounter = Meter.CreateCounter<long>(
        "mapping.fallback.learned"
    );
    private static readonly Counter<long> UnmappedCounter = Meter.CreateCounter<long>(
        "mapping.unmapped"
    );

    public async Task<EspnMapping> Map(EspnPlayerRef reference, CancellationToken ct = default)
    {
        var tags = new TagList
        {
            { "pos", reference.Position ?? "UNK" },
            { "team", reference.ProTeam ?? "FA" },
        };

        // 1) Crosswalk: ESPN id -> internal id.
        var internalId = crosswalk.MapEspnToInternal(reference.EspnId);
        var crosswalkHit = !string.IsNullOrWhiteSpace(internalId);

        // 2) On a crosswalk hit, resolve the internal id to detail.
        if (crosswalkHit)
        {
            var dto = await resolver.ResolveByInternalId(internalId!, ct).ConfigureAwait(false);
            if (dto is not null)
            {
                CrosswalkHitCounter.Add(1, tags);
                logger.LogInformation(
                    "[CROSSWALK] mapped ESPN({EspnId}) '{Name}' -> internal '{InternalId}' "
                        + "[ESPN {EPos}/{ETeam}] => [Sleeper {SPos}/{STeam}]",
                    reference.EspnId,
                    reference.Name,
                    dto.PlayerId,
                    reference.Position,
                    reference.ProTeam,
                    dto.Position,
                    dto.NflTeam
                );

                // Highlight metadata drift between the ESPN reference and the Sleeper snapshot.
                if (
                    !string.Equals(
                        reference.Position,
                        dto.Position,
                        StringComparison.OrdinalIgnoreCase
                    )
                    || !string.Equals(
                        reference.ProTeam,
                        dto.NflTeam,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    logger.LogDebug(
                        "[CROSSWALK] metadata mismatch for ESPN({EspnId}) '{Name}': "
                            + "ESPN {EPos}/{ETeam} vs Sleeper {SPos}/{STeam}",
                        reference.EspnId,
                        reference.Name,
                        reference.Position,
                        reference.ProTeam,
                        dto.Position,
                        dto.NflTeam
                    );
                }

                return new EspnMapping(dto, EspnMappingOutcome.CrosswalkHit);
            }

            // 3) Crosswalk hit whose detail resolves to null (stale mapping). Recover via name
            // fallback when a name is present (ADR-0001), otherwise stay unmapped. The crosswalk
            // did hit, so this is NOT counted as a crosswalk miss — the fallback/unmapped counters
            // carry it, keeping stale entries distinct from genuine misses (see ADR-0001).
            logger.LogDebug(
                "[CROSSWALK] stale mapping ESPN({EspnId}) -> internal '{InternalId}' resolved to nothing",
                reference.EspnId,
                internalId
            );
        }
        else
        {
            // Genuine crosswalk miss: no entry existed for this ESPN id.
            CrosswalkMissCounter.Add(1, tags);
        }

        // 4)/5) No name to match on -> unmapped ("couldn't try", distinct from "tried and missed").
        if (string.IsNullOrWhiteSpace(reference.Name))
        {
            UnmappedCounter.Add(1, tags);
            return new EspnMapping(null, EspnMappingOutcome.Unmapped);
        }

        // Name fallback: resolver does name + (position, pro team) matching via the ranker.
        PlayerDto? match;
        try
        {
            match = await resolver
                .ResolveByNameAndMeta(reference.Name, reference.Position, reference.ProTeam, ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // A failed fallback attempt is still a fallback miss; log the exception.
            FallbackMissCounter.Add(1, tags);
            logger.LogWarning(
                ex,
                "fallback resolver failed for '{Name}' (ESPN id {EspnId})",
                reference.Name,
                reference.EspnId
            );
            return new EspnMapping(null, EspnMappingOutcome.FallbackMiss);
        }

        if (match is null)
        {
            FallbackMissCounter.Add(1, tags);
            logger.LogInformation(
                "no match for ESPN({EspnId}) '{Name}' [{Pos}/{Team}]",
                reference.EspnId,
                reference.Name,
                reference.Position,
                reference.ProTeam
            );
            return new EspnMapping(null, EspnMappingOutcome.FallbackMiss);
        }

        FallbackHitCounter.Add(1, tags);
        logger.LogInformation(
            "fallback matched ESPN({EspnId}) '{Name}' -> internal '{InternalId}' [{Pos}/{Team}]",
            reference.EspnId,
            reference.Name,
            match.PlayerId,
            reference.Position,
            reference.ProTeam
        );

        // Forward the learn-back to the crosswalk (conflict resolution, persistence, and locking
        // stay its responsibility). Learned reflects its return.
        var learned = crosswalk.TryLearnEspnToInternal(reference.EspnId, match.PlayerId);
        if (learned)
        {
            FallbackLearnedCounter.Add(1, tags);
            logger.LogDebug(
                "learned crosswalk mapping ESPN({EspnId}) -> internal '{InternalId}'",
                reference.EspnId,
                match.PlayerId
            );
        }

        return new EspnMapping(match, EspnMappingOutcome.FallbackHit, learned);
    }
}
