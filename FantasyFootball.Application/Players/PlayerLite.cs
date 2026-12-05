namespace FantasyFootball.Application.Players;

/// <summary>Minimal player metadata used by the app.</summary>
public sealed record PlayerLite(
    string PlayerId,
    string FullName,
    string Position,
    string NflTeam,
    int? SearchRank = null,
    // Injury status code (see InjuryVocabulary), or null when healthy.
    string? InjuryStatus = null
);
