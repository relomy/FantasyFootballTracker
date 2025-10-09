namespace FantasyFootball.Application.Players;

/// <summary>Minimal player metadata used by the app.</summary>
public sealed record PlayerLite(string FullName, string Position, string NflTeam);
