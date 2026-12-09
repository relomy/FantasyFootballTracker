namespace FantasyFootball.Application.WaiverRanks;

/// <summary>
/// A group of analysts whose consensus is shown as Waiver rankings. Each panel's rankings stand
/// alone, never merged with another's (docs/adr/0006).
/// </summary>
public enum ExpertPanel
{
    FantasyPros,
    FantasyFootballers,
}
