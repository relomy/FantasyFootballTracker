using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Application.Players;

/// <summary>
/// The enrichment step that flags the roster players whose NFL team is on its bye week this week
/// (GLOSSARY.md "Bye week"). A player's team is the one the roster names. When the bye weeks
/// cannot be read every player is unknown (read failed); the source never throws (docs/adr/0004).
/// </summary>
public static class RosterByeWeeks
{
    public static async Task<RosterDto> AttachAsync(
        RosterDto roster,
        IByeWeekSource byeWeeks,
        CancellationToken ct
    )
    {
        var known = await byeWeeks.GetAsync(ct);
        return roster.MapPlayers(p => p with { ByeThisWeek = known.IsOnByeThisWeek(p.NflTeam) });
    }
}
