using System.Globalization;
using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Infrastructure.Players;

/// <summary>
/// ESPN's D/ST player id for a Sleeper DEF row, whose payload carries no <c>espn_id</c>. Recorded
/// live (wiki issue172-pr2-espn-evidence): every ESPN D/ST id is <c>-(16000 + proTeamId)</c>. Each
/// team code's proTeamId comes from ESPN's own abbreviations (<see cref="EspnApiClient"/>),
/// canonicalised as the crosswalk does (<see cref="EspnCrosswalkDrift.NormalizeTeam"/>: ESPN WSH is
/// Sleeper WAS). A team code not listed has no D/ST id.
/// </summary>
internal static class EspnDefenseIds
{
    // Where two ids share a code (CLE is 5 and the legacy 35), the lowest wins: it is the one
    // ESPN's proTeamSchedules_wl lists.
    private static readonly Dictionary<string, int> ProTeamIdBySleeperCode = EspnApiClient
        .ProTeamAbbrevsById.GroupBy(kv => EspnCrosswalkDrift.NormalizeTeam(kv.Value))
        .ToDictionary(g => g.Key, g => g.Min(kv => kv.Key), StringComparer.OrdinalIgnoreCase);

    public static string? ForTeam(string? sleeperTeamCode) =>
        sleeperTeamCode is not null
        && ProTeamIdBySleeperCode.TryGetValue(sleeperTeamCode, out var proTeamId)
            ? (-(16000 + proTeamId)).ToString(CultureInfo.InvariantCulture)
            : null;
}
