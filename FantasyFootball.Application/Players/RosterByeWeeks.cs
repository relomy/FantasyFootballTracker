using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Application.Players;

/// <summary>
/// The enrichment step that flags the roster players whose NFL team is on its bye week this week
/// (GLOSSARY.md "Bye week"). A player's team is the one the roster names. When the bye weeks are
/// unknown nobody is flagged; the source never throws for a failed read (docs/adr/0004).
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
        return roster with
        {
            Teams = roster
                .Teams.Select(team =>
                    team with
                    {
                        Players = team
                            .Players.Select(p =>
                                p with
                                {
                                    ByeThisWeek = known.IsOnByeThisWeek(p.NflTeam),
                                }
                            )
                            .ToList(),
                    }
                )
                .ToList(),
        };
    }
}
