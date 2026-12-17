using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Application.Players;

/// <summary>
/// Full per-player detail: the <see cref="PlayerLite"/> search fields plus Tier-1
/// enrichment (injury status, bye week, age/experience). Projected from the catalog
/// snapshot for detail-by-id; search still uses the lighter <see cref="PlayerLite"/>.
/// </summary>
public sealed record PlayerDetail(
    string PlayerId,
    string FullName,
    string Position,
    string NflTeam,
    // Mirrors PlayerLite for shape-compatibility with ToLite(); the catalog leaves it null
    // (search ranking is computed by the index, not carried on the projection).
    int? SearchRank = null,
    // Injury status code (see InjuryVocabulary), normalized once when the catalog is built.
    string? InjuryStatus = null,
    // Known week (null: no team) or unknown with a reason; null when not checked here.
    Checked<int?, ByeReason>? ByeWeek = null,
    int? Age = null,
    int? YearsExperience = null
)
{
    /// <summary>Projects down to the lightweight search hit.</summary>
    public PlayerLite ToLite() =>
        new(PlayerId, FullName, Position, NflTeam, SearchRank, InjuryStatus);
}
