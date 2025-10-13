namespace FantasyFootball.Infrastructure.Configuration;

public sealed class EspnOptions
{
    public bool Enabled { get; init; }
    public int Season { get; init; } = DateTime.UtcNow.Year;
    public required string EspnS2 { get; init; } // secret
    public required string Swid { get; init; } // secret
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(10);
}
