using System.Globalization;
using System.Text.Json;
using FantasyFootball.Infrastructure.Caching;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// Names a bare ESPN player id. A transaction carries the id alone, so the mapper cannot fall back
/// to a name; this knows every player ESPN lists.
/// </summary>
public interface IEspnPlayerIndex
{
    /// <summary>The player's reference with name, position and pro team; null when ESPN lists no such id or the read failed.</summary>
    Task<EspnPlayerRef?> FindAsync(string espnId, CancellationToken ct);
}

/// <summary>
/// ESPN's public list of every player in the season (<c>/players?view=players_wl</c>): id, name,
/// position and pro team, about 11,600 players and 300 KB on the wire. No credentials are needed or
/// sent: it reads through its own <see cref="ClientName"/> HTTP client, apart from the league
/// reads'. The endpoint answers only a short default list unless the request carries an
/// <c>X-Fantasy-Filter</c> header with a <c>players</c> key, so it always does. Names do not
/// change, so the list is kept <see cref="IndexFor"/> in the process-wide cache this singleton
/// holds. A failed read is remembered for <see cref="FailureFor"/> and leaves every player unknown
/// meanwhile; a read the caller cancelled is never remembered and propagates.
/// </summary>
public sealed class EspnPlayerIndex(
    IHttpClientFactory http,
    IOptions<EspnOptions> options,
    TimeProvider clock,
    ILogger<EspnPlayerIndex> logger
) : IEspnPlayerIndex
{
    public const string ClientName = "espn-players";

    public static readonly TimeSpan IndexFor = TimeSpan.FromHours(24);
    public static readonly TimeSpan FailureFor = TimeSpan.FromMinutes(1);

    // Above ESPN's whole list (about 11.6k players in 2026); without a "players" filter ESPN
    // returns only a small default page.
    private const string Filter = """{"players":{"limit":20000}}""";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly TtlCache<IReadOnlyDictionary<string, EspnPlayerRef>> _seasons = new(clock);

    public async Task<EspnPlayerRef?> FindAsync(string espnId, CancellationToken ct)
    {
        try
        {
            var season = options.Value.Season;
            var index = await _seasons
                .GetOrLoadAsync(
                    $"{season}",
                    () =>
                        ReadTimeout.AsFailureAsync(
                            () => LoadAsync(season, ct),
                            $"the {season} ESPN player list",
                            ct
                        ),
                    _ => IndexFor,
                    FailureFor,
                    ReadTimeout.Remember(ct)
                )
                .ConfigureAwait(false);
            return index.GetValueOrDefault(espnId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The player stays unmapped, as it was before the list existed. A remembered failure
            // answers every player, so only the read itself logs at Warning.
            logger.LogDebug(ex, "ESPN player list unavailable for ESPN({EspnId})", espnId);
            return null;
        }
    }

    private async Task<IReadOnlyDictionary<string, EspnPlayerRef>> LoadAsync(
        int season,
        CancellationToken ct
    )
    {
        try
        {
            return await ReadAsync(season, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "ESPN player list could not be read");
            throw new InvalidOperationException("ESPN player list could not be read.", ex);
        }
    }

    private async Task<IReadOnlyDictionary<string, EspnPlayerRef>> ReadAsync(
        int season,
        CancellationToken ct
    )
    {
        var url =
            $"https://lm-api-reads.fantasy.espn.com/apis/v3/games/ffl/seasons/{season}/players?view=players_wl";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("X-Fantasy-Filter", Filter);
        using var res = await http.CreateClient(ClientName)
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        res.EnsureSuccessStatusCode();
        await using var stream = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var players =
            await JsonSerializer
                .DeserializeAsync<List<EspnIndexedPlayer>>(stream, Json, ct)
                .ConfigureAwait(false)
            ?? throw new JsonException("ESPN players_wl payload is not a player list.");
        return players
            .DistinctBy(p => p.Id)
            .Select(p => new EspnPlayerRef(
                p.Id.ToString(CultureInfo.InvariantCulture),
                p.FullName,
                EspnApiClient.MapEspnPosition(p.DefaultPositionId),
                EspnApiClient.MapEspnProTeam(p.ProTeamId)
            ))
            .ToDictionary(r => r.EspnId, StringComparer.Ordinal);
    }
}

internal sealed record EspnIndexedPlayer(
    long Id,
    string? FullName,
    int DefaultPositionId,
    int ProTeamId
);
