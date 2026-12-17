namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>How Sleeper rosters are named on the wire and when no team name is known.</summary>
internal static class TeamIds
{
    /// <summary>The team id of a roster: <c>r{rosterId}</c>.</summary>
    public static string ForRoster(int rosterId) => $"r{rosterId}";

    /// <summary>The roster id a team id names; false for an id that is not <c>r{rosterId}</c>.</summary>
    public static bool TryRosterId(string? teamId, out int rosterId)
    {
        rosterId = 0;
        return teamId is { Length: > 1 }
            && teamId[0] == 'r'
            && int.TryParse(
                teamId.AsSpan(1),
                System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,
                out rosterId
            );
    }

    /// <summary>The name shown for a roster that has no team name.</summary>
    public static string FallbackName(int rosterId) => $"Team {rosterId}";
}
