// Prints the league id and name of each NFL league a Sleeper user is in this season, for
// Leagues:sleeper or LEAGUE_IDS_SLEEPER. Reads Sleeper's public API only; changes no files.
// Usage, from the repo root: dotnet run scripts/sleeper-leagues.cs -- <username-or-user-id>
#:project ../FantasyFootball.Infrastructure/FantasyFootball.Infrastructure.csproj
// File-based apps default to AOT, which turns off the reflection-based JSON the client uses.
#:property PublishAot=false

using System.Text.Json;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using Microsoft.Extensions.Configuration;

if (args is not [var who] || string.IsNullOrWhiteSpace(who) || who.StartsWith('-'))
{
    await Console.Error.WriteLineAsync("usage: sleeper-leagues.cs <username-or-user-id>");
    return 2;
}

try
{
    var settings = new ConfigurationBuilder()
        .AddJsonFile(Path.GetFullPath("FantasyFootball.Api/appsettings.json"))
        .Build();
    using var http = new HttpClient
    {
        BaseAddress = ExternalApiUrls.Require(settings, ExternalApiUrls.Sleeper),
        Timeout = TimeSpan.FromSeconds(15),
    };

    var result = await SleeperUserLeagues.ListAsync(http, who);
    if (result is null)
    {
        await Console.Error.WriteLineAsync($"error: Sleeper has no user '{who}'.");
        return 1;
    }

    if (result.Leagues.Count == 0)
        await Console.Error.WriteLineAsync(
            $"'{who}' has no leagues for the {result.Season} season."
        );

    foreach (var league in result.Leagues)
        await Console.Out.WriteLineAsync($"{league.LeagueId}\t{league.Name}");
    return 0;
}
catch (Exception ex)
    when (ex
            is HttpRequestException
                or JsonException
                or OperationCanceledException
                or InvalidOperationException
                or IOException
    )
{
    await Console.Error.WriteLineAsync($"error: Sleeper league lookup failed: {ex.Message}");
    return 1;
}
