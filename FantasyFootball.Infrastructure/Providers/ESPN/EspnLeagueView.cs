using System.Globalization;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// A team as the league website names it: its full name, its first owner's name, and the owner
/// SWIDs it lists. The SWIDs are identity tokens, surfaced and never interpreted (docs/adr/0005).
/// </summary>
public sealed record EspnTeamInfo(string Name, string OwnerName, IReadOnlyList<string> OwnerSwids)
{
    /// <summary>The first owner's SWID, or null when the team lists none.</summary>
    public string? FirstOwnerSwid => OwnerSwids.Count > 0 ? OwnerSwids[0] : null;

    /// <summary>The owner's name, or null when there is none to name.</summary>
    public string? NamedOwner => OwnerName.Length > 0 ? OwnerName : null;
}

/// <summary>
/// One resolved view of a league's website metadata: team names, owner names, owner SWIDs and
/// lineup slot counts. Rosters, lineup slots, waivers and activity all read this, so a team and an
/// owner are named one way everywhere, whether the view was just fetched or read from the cache.
/// </summary>
public sealed class EspnLeagueView
{
    /// <summary>A league whose website metadata could not be read: every team is named by its id.</summary>
    public static EspnLeagueView Empty { get; } = new(new Dictionary<int, EspnTeamInfo>(), null);

    public EspnLeagueView(
        IReadOnlyDictionary<int, EspnTeamInfo> teams,
        IReadOnlyDictionary<string, int>? lineupSlotCounts
    )
    {
        Teams = teams;
        LineupSlotCounts = lineupSlotCounts;
    }

    public IReadOnlyDictionary<int, EspnTeamInfo> Teams { get; }

    /// <summary>Lineup slot id -> count; null when ESPN sent none.</summary>
    public IReadOnlyDictionary<string, int>? LineupSlotCounts { get; }

    /// <summary>
    /// The team's full name, else its abbreviation, else "Team {id}".
    /// </summary>
    public string TeamName(int teamId) =>
        Teams.TryGetValue(teamId, out var team) ? team.Name : FallbackName(teamId);

    private static string FallbackName(int teamId) =>
        $"Team {teamId.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>The team's owner SWIDs; empty for a team the website does not list.</summary>
    public IReadOnlyList<string> OwnerSwids(int teamId) =>
        Teams.TryGetValue(teamId, out var team) ? team.OwnerSwids : [];

    /// <summary>The team's first owner's name; empty when there is none to name.</summary>
    public string OwnerName(int teamId) =>
        Teams.TryGetValue(teamId, out var team) ? team.OwnerName : "";

    internal static EspnLeagueView From(EspnLeagueWebsite? site)
    {
        var members = (site?.Members ?? [])
            .Where(m => !string.IsNullOrWhiteSpace(m.Id))
            .GroupBy(m => m.Id!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var teams = new Dictionary<int, EspnTeamInfo>();
        foreach (var team in (site?.Teams ?? []).Where(t => t.Id != 0))
        {
            teams.TryAdd(team.Id, TeamOf(team, members));
        }

        return new EspnLeagueView(teams, site?.LineupSlotCounts);
    }

    private static EspnTeamInfo TeamOf(EspnTeamStub team, Dictionary<string, EspnMember> members)
    {
        var swids = (team.Owners ?? [])
            .OfType<string>()
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .ToArray();
        var owner =
            swids.Length > 0 && members.TryGetValue(swids[0], out var member) ? NameOf(member) : "";
        return new EspnTeamInfo(TeamNameOf(team), owner, swids);
    }

    private static string TeamNameOf(EspnTeamStub team)
    {
        if (!string.IsNullOrWhiteSpace(team.Name))
            return team.Name.Trim();
        return string.IsNullOrWhiteSpace(team.Abbrev) ? FallbackName(team.Id) : team.Abbrev;
    }

    // The one owner-name rule: first and last name, trimmed, when either is present; otherwise
    // the display name; otherwise empty.
    private static string NameOf(EspnMember member)
    {
        var full = $"{member.FirstName} {member.LastName}".Trim();
        return full.Length > 0 ? full : member.DisplayName?.Trim() ?? "";
    }
}
