// FantasyFootball.Infrastructure/Providers/Espn/Models.cs
namespace FantasyFootball.Infrastructure.Providers.Espn;

public sealed class EspnLeague
{
    public string? Id { get; set; }
    public string? Name { get; set; }
}

public sealed class EspnLeagueWithRosters
{
    public List<EspnTeam>? Teams { get; set; }
}

public sealed class EspnTeam
{
    public int? Id { get; set; }
    public string? Location { get; set; }
    public string? Nickname { get; set; }
    public EspnRoster? Roster { get; set; }
}

public sealed class EspnRoster
{
    public List<EspnRosterEntry>? Entries { get; set; }
}

public sealed class EspnRosterEntry
{
    public long? PlayerId { get; set; }
}

public sealed class EspnTeamRoster
{
    public string TeamId { get; set; } = "0";
    public string TeamName { get; set; } = "";
    public string? Owner { get; set; } = "";
    public string[] PlayerIds { get; set; } = Array.Empty<string>(); // ESPN numeric ids as strings
}

public sealed class EspnWaiver { /* fill later */
}
