namespace FantasyFootball.Application.Dtos;

/// <summary>
/// Confidence that a name-fallback match is the right player. Gates whether the match may be
/// persisted to the learned crosswalk: a low-confidence match is served for the current request but
/// never written, so an ambiguous same-name guess cannot poison the sidecar permanently (#21).
/// </summary>
public enum MatchConfidence
{
    /// <summary>Ambiguous — a close runner-up exists (e.g. two players share the name). Serve, do not persist.</summary>
    Low,

    /// <summary>Unambiguous — the match clears the runner-up by a clear margin. Safe to learn.</summary>
    High,
}

/// <summary>Result of a name-fallback resolution: the matched player plus how much to trust it.</summary>
public sealed record NameMatch(PlayerDto Player, MatchConfidence Confidence);
