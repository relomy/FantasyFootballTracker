namespace FantasyFootball.Application.Players;

/// <summary>Metadata about the players catalog.</summary>
public sealed record PlayersCatalogStatus(string? Etag, DateTimeOffset? LastUpdatedUtc, int Count);
