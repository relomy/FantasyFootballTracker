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
    ILogger<EspnPlayerMapper> logger,
    IEspnPlayerIndex? index = null // names a bare id; absent leaves such an id to the crosswalk alone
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
    private static readonly Counter<long> FallbackLowConfidenceCounter = Meter.CreateCounter<long>(
        "mapping.fallback.low_confidence"
    );
    private static readonly Counter<long> UnmappedCounter = Meter.CreateCounter<long>(
        "mapping.unmapped"
    );

    // Always-on drift signal, normalized (DST≡DEF, team codes canonicalized). Detection only.
    private static readonly Counter<long> DriftHardCounter = Meter.CreateCounter<long>(
        "drift.hard"
    );
    private static readonly Counter<long> DriftSoftCounter = Meter.CreateCounter<long>(
        "drift.soft"
    );
    private const string DriftSourcePlaceholder = "unknown";

    public Task<EspnMapping> Map(EspnPlayerRef reference, CancellationToken ct = default) =>
        Map(reference, EspnMappingMode.Roster, ct);

    public async Task<EspnMapping> Map(
        EspnPlayerRef reference,
        EspnMappingMode mode,
        CancellationToken ct = default
    )
    {
        var tags = new TagList
        {
            { "pos", reference.Position ?? "UNK" },
            { "team", reference.ProTeam ?? "FA" },
        };
        // The mapping and drift counters measure roster mapping only; a bulk lookup counts nothing.
        var metrics = new MappingMetrics(mode == EspnMappingMode.Roster, tags);
        // Each mapping's own line: Information on roster reads, Debug on bulk lookups.
        var level = mode == EspnMappingMode.Roster ? LogLevel.Information : LogLevel.Debug;

        // 1) Crosswalk: ESPN id -> internal id.
        var internalId = crosswalk.MapEspnToInternal(reference.EspnId);
        var crosswalkHit = !string.IsNullOrWhiteSpace(internalId);

        // 2) On a crosswalk hit, resolve the internal id to detail.
        if (crosswalkHit)
        {
            var dto = await resolver.ResolveByInternalId(internalId!, ct).ConfigureAwait(false);
            if (dto is not null)
            {
                metrics.Add(CrosswalkHitCounter);
                logger.Log(
                    level,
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
                RecordDrift(reference, dto, metrics);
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
            metrics.Add(CrosswalkMissCounter);
        }

        return await FallbackAsync(reference, metrics, mode, level, ct).ConfigureAwait(false);
    }

    // Normalized drift signal between the ESPN reference and the Sleeper snapshot. DST≡DEF and
    // canonicalized team codes are collapsed first, so defenses and code aliases (e.g. WSH/WAS) no
    // longer register as false mismatches. Detection only (ADR-0002).
    private void RecordDrift(EspnPlayerRef reference, PlayerDto dto, MappingMetrics metrics)
    {
        var drift = EspnCrosswalkDrift.Classify(
            reference.Position,
            reference.ProTeam,
            dto.Position,
            dto.NflTeam
        );
        if (drift == DriftKind.None)
            return;

        var driftTags = new TagList
        {
            { "pos", reference.Position ?? "UNK" },
            { "team", reference.ProTeam ?? "FA" },
            { "source", DriftSourcePlaceholder },
        };
        metrics.Add(drift == DriftKind.Hard ? DriftHardCounter : DriftSoftCounter, driftTags);

        logger.LogDebug(
            "[CROSSWALK] {Drift} drift for ESPN({EspnId}) '{Name}': "
                + "ESPN {EPos}/{ETeam} vs Sleeper {SPos}/{STeam}",
            drift,
            reference.EspnId,
            reference.Name,
            reference.Position,
            reference.ProTeam,
            dto.Position,
            dto.NflTeam
        );
    }

    // 4)/5) The name fallback. A lookup never learns what it finds.
    private async Task<EspnMapping> FallbackAsync(
        EspnPlayerRef reference,
        MappingMetrics metrics,
        EspnMappingMode mode,
        LogLevel level,
        CancellationToken ct
    )
    {
        reference = await NamedAsync(reference, ct).ConfigureAwait(false);

        // No name to match on -> unmapped ("couldn't try", distinct from "tried and missed").
        if (string.IsNullOrWhiteSpace(reference.Name))
        {
            metrics.Add(UnmappedCounter);
            return new EspnMapping(null, EspnMappingOutcome.Unmapped);
        }

        // Name fallback: resolver does name + (position, pro team) matching via the ranker.
        NameMatch? match;
        try
        {
            match = await resolver
                .ResolveByNameAndMeta(reference.Name, reference.Position, reference.ProTeam, ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A failed fallback attempt is still a fallback miss; log the exception.
            metrics.Add(FallbackMissCounter);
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
            metrics.Add(FallbackMissCounter);
            logger.Log(
                level,
                "no match for ESPN({EspnId}) '{Name}' [{Pos}/{Team}]",
                reference.EspnId,
                reference.Name,
                reference.Position,
                reference.ProTeam
            );
            return new EspnMapping(null, EspnMappingOutcome.FallbackMiss);
        }

        metrics.Add(FallbackHitCounter);
        logger.Log(
            level,
            "fallback matched ESPN({EspnId}) '{Name}' -> internal '{InternalId}' [{Pos}/{Team}] ({Confidence})",
            reference.EspnId,
            reference.Name,
            match.Player.PlayerId,
            reference.Position,
            reference.ProTeam,
            match.Confidence
        );

        var learned = mode == EspnMappingMode.Roster && Learn(reference, match, metrics.Tags);
        return new EspnMapping(match.Player, EspnMappingOutcome.FallbackHit, learned);
    }

    // A bare id (a transaction names no one) is named by ESPN's player list, so it gets the same
    // position and pro team match as a roster reference. Any other reference is returned as is.
    private async Task<EspnPlayerRef> NamedAsync(EspnPlayerRef reference, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(reference.Name) || index is null)
            return reference;
        return await index.FindAsync(reference.EspnId, ct).ConfigureAwait(false) ?? reference;
    }

    // Only persist high-confidence matches. A low-confidence match (a close same-name runner-up
    // exists) is served for this request but never written to the learned crosswalk — that is the
    // "one bad name-match poisons permanently" failure (#21). The learn-back stays the crosswalk's
    // responsibility (conflict resolution, persistence, locking); the return reflects its answer.
    private bool Learn(EspnPlayerRef reference, NameMatch match, TagList tags)
    {
        var playerId = match.Player.PlayerId;
        if (match.Confidence != MatchConfidence.High)
        {
            FallbackLowConfidenceCounter.Add(1, tags);
            logger.LogDebug(
                "not learning low-confidence match ESPN({EspnId}) -> internal '{InternalId}' "
                    + "(ambiguous name); served for this request only",
                reference.EspnId,
                playerId
            );
            return false;
        }

        if (!crosswalk.TryLearnEspnToInternal(reference.EspnId, playerId))
            return false;
        FallbackLearnedCounter.Add(1, tags);
        logger.LogDebug(
            "learned crosswalk mapping ESPN({EspnId}) -> internal '{InternalId}'",
            reference.EspnId,
            playerId
        );
        return true;
    }

    // Counts a measurement only when enabled: roster mapping counts, a bulk lookup does not.
    private readonly record struct MappingMetrics(bool Enabled, TagList Tags)
    {
        public void Add(Counter<long> counter) => Add(counter, Tags);

        public void Add(Counter<long> counter, TagList tags)
        {
            if (Enabled)
                counter.Add(1, tags);
        }
    }
}
