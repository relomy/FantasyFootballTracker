using System.Globalization;
using System.Text.Json;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// The ESPN mRoster + mTeam payload as team rosters. Pure: the payload and the league's
/// <see cref="EspnLeagueView"/> in, rosters out, no request and no cache.
/// </summary>
public static class EspnRosterParser
{
    /// <summary>
    /// A missing or malformed teams array is a failed load, never a league with no teams
    /// (docs/adr/0004); EspnProvider turns this into ProviderUnavailableException.
    /// </summary>
    public static IReadOnlyList<EspnTeamRoster> Parse(
        JsonElement root,
        string leagueId,
        EspnLeagueView league
    )
    {
        if (
            root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("teams", out var teamsNode)
            || teamsNode.ValueKind != JsonValueKind.Array
        )
        {
            throw new JsonException(
                $"ESPN mRoster payload for league {leagueId} has no teams array."
            );
        }

        var output = new List<EspnTeamRoster>(teamsNode.GetArrayLength());
        foreach (var teamNode in teamsNode.EnumerateArray())
        {
            output.Add(ParseTeamRoster(teamNode, league));
        }

        return output;
    }

    private static EspnTeamRoster ParseTeamRoster(JsonElement teamNode, EspnLeagueView league)
    {
        var teamId = teamNode.TryGetProperty("id", out var idNode) ? idNode.GetInt32() : 0;

        var team = new EspnTeamRoster
        {
            TeamId = teamId.ToString(CultureInfo.InvariantCulture),
            TeamName = league.TeamName(teamId),
            Owner = league.OwnerName(teamId),
            OwnerSwids = league.OwnerSwids(teamId),
        };

        team.Players.AddRange(ParseRosterPlayers(teamNode));

        ApplyOverallRecord(team, teamNode);

        return team;
    }

    // record.overall from the mTeam half of the roster read; any missing level leaves values null.
    private static void ApplyOverallRecord(EspnTeamRoster team, JsonElement teamNode)
    {
        if (!TryGetObject(teamNode, "record", out var record))
            return;
        if (!TryGetObject(record, "overall", out var overall))
            return;

        team.Wins = ReadInt(overall, "wins");
        team.Losses = ReadInt(overall, "losses");
        team.Ties = ReadInt(overall, "ties");
        team.PointsFor = ReadDecimal(overall, "pointsFor");
    }

    private static bool TryGetObject(JsonElement node, string name, out JsonElement value) =>
        node.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Object;

    private static int? ReadInt(JsonElement node, string name) =>
        node.TryGetProperty(name, out var v)
        && v.ValueKind == JsonValueKind.Number
        && v.TryGetInt32(out var i)
            ? i
            : null;

    private static decimal? ReadDecimal(JsonElement node, string name) =>
        node.TryGetProperty(name, out var v)
        && v.ValueKind == JsonValueKind.Number
        && v.TryGetDecimal(out var d)
            ? d
            : null;

    private static List<EspnRosterPlayer> ParseRosterPlayers(JsonElement teamNode)
    {
        var players = new List<EspnRosterPlayer>();

        if (
            !teamNode.TryGetProperty("roster", out var rosterEl)
            || !rosterEl.TryGetProperty("entries", out var entriesEl)
            || entriesEl.ValueKind != JsonValueKind.Array
        )
        {
            return players;
        }

        foreach (var entryEl in entriesEl.EnumerateArray())
        {
            var player = ParseRosterPlayer(entryEl);
            if (player is not null)
            {
                players.Add(player);
            }
        }

        return players;
    }

    private static EspnRosterPlayer? ParseRosterPlayer(JsonElement entryEl)
    {
        if (!entryEl.TryGetProperty("playerPoolEntry", out var ppeEl))
        {
            return null;
        }

        if (!ppeEl.TryGetProperty("player", out var playerEl))
        {
            return null;
        }

        var espnId = playerEl.TryGetProperty("id", out var id2)
            ? id2.GetInt64().ToString(CultureInfo.InvariantCulture)
            : "";
        if (string.IsNullOrWhiteSpace(espnId))
        {
            return null;
        }

        var fullName = playerEl.TryGetProperty("fullName", out var fn) ? fn.GetString() ?? "" : "";
        var posId = playerEl.TryGetProperty("defaultPositionId", out var pos) ? pos.GetInt32() : 0;
        var teamIdNfl = playerEl.TryGetProperty("proTeamId", out var pt) ? pt.GetInt32() : -1;

        return new EspnRosterPlayer
        {
            EspnId = espnId,
            FullName = fullName,
            Position = EspnPlayerCodes.Position(posId),
            ProTeam = EspnPlayerCodes.ProTeam(teamIdNfl),
            LineupSlotId = ParseLineupSlotId(entryEl),
        };
    }

    private static int? ParseLineupSlotId(JsonElement entryEl) =>
        entryEl.TryGetProperty("lineupSlotId", out var slotEl)
        && slotEl.ValueKind == JsonValueKind.Number
        && slotEl.TryGetInt32(out var slotId)
            ? slotId
            : null;
}
