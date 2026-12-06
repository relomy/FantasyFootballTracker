using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Application.Players;

/// <summary>The shared walk of the roster enrichment steps over every team's players.</summary>
internal static class RosterPlayers
{
    /// <summary>The roster with <paramref name="map"/> applied to every player on every team.</summary>
    public static RosterDto MapPlayers(this RosterDto roster, Func<PlayerDto, PlayerDto> map) =>
        roster with
        {
            Teams = roster
                .Teams.Select(team => team with { Players = team.Players.Select(map).ToList() })
                .ToList(),
        };
}
