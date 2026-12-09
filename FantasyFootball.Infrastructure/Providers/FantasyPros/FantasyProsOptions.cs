namespace FantasyFootball.Infrastructure.Providers.FantasyPros;

/// <summary>The <c>FantasyPros</c> configuration section.</summary>
public sealed class FantasyProsOptions
{
    /// <summary>Sent only in the x-api-key header. Empty disables Waiver ranks.</summary>
    public string? ApiKey { get; set; }
}
