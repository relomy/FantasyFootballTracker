namespace FantasyFootball.Infrastructure.Configuration;

public sealed class EspnOptions
{
    /// <summary>
    /// First month that defaults to the current year's season. Earlier months (the
    /// January–February playoffs) still belong to the season that started the previous year.
    /// </summary>
    public const int SeasonCutoffMonth = 3;

    public bool Enabled { get; init; }

    /// <summary>The ESPN season year. An explicit <c>Espn:Season</c> setting wins over the default.</summary>
    public int Season { get; init; } = DefaultSeason(DateTime.UtcNow);
    public required string EspnS2 { get; init; } // secret
    public required string Swid { get; init; } // secret
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>The season in progress at <paramref name="utcNow"/>.</summary>
    public static int DefaultSeason(DateTime utcNow) =>
        utcNow.Month < SeasonCutoffMonth ? utcNow.Year - 1 : utcNow.Year;
}
