using System.Diagnostics;
using System.Net;
using FantasyFootball.Api.Composition;
using FantasyFootball.Api.ErrorHandling;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.Services;
using FantasyFootball.Application.Trending;
using FantasyFootball.Application.Validation;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Identity;
using FantasyFootball.Infrastructure.Players;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;
using Polly;
using Polly.Extensions.Http;

var builder = WebApplication.CreateBuilder(args);

// add /data path provider
builder.Services.AddSingleton<IAppDataPathProvider, WebHostDataPathProvider>();

// ---------- logging
builder.Services.AddLogging(logging =>
{
    logging.ClearProviders();
    logging.AddConsole();
    logging.AddDebug();
});

builder.Services.AddHttpLogging(o =>
{
    o.LoggingFields =
        HttpLoggingFields.RequestPropertiesAndHeaders
        | HttpLoggingFields.ResponsePropertiesAndHeaders
        | HttpLoggingFields.Duration;

    // By default, sensitive headers (Authorization) are redacted. We keep defaults.
    // If you need to include extra headers later, add them carefully:
    // o.RequestHeaders.Add("X-Correlation-Id");
});

// ---------- JSON options (camelCase)
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    // Serialize enums as camelCase strings (e.g. ownership availability) for a stable JSON contract.
    options.SerializerOptions.Converters.Add(
        new System.Text.Json.Serialization.JsonStringEnumConverter(
            System.Text.Json.JsonNamingPolicy.CamelCase
        )
    );
});

// ---------- Swagger/OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc(
        "v1",
        new OpenApiInfo
        {
            Title = "Fantasy Football Tracker API",
            Version = "v1",
            Description = "Minimal API for league/roster/waivers.",
        }
    );
});

// ---------- CORS (restricted to Cors:AllowedOrigins)
const string DevCors = "DevCors";
builder.Services.AddCors(o =>
{
    var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
    o.AddPolicy(
        DevCors,
        p =>
        {
            p.WithOrigins(origins ?? Array.Empty<string>())
                .AllowAnyHeader()
                .AllowAnyMethod()
                // enable this when you need cookies/auth headers from the browser:
                //.AllowCredentials()
            ;
        }
    );
});

builder.Services.AddOptions();
builder.Services.Configure<SleeperStoreOptions>(builder.Configuration.GetSection("PlayersStore"));
builder.Services.Configure<EspnOptions>(builder.Configuration.GetSection("Espn"));
builder.Services.Configure<TrendingCacheOptions>(options =>
{
    var minutes = builder.Configuration.GetValue("Trending:CacheFreshnessMinutes", 5);
    options.Freshness = TimeSpan.FromMinutes(Math.Max(1, minutes));
});

// Memory cache for players catalog
builder.Services.AddMemoryCache();
builder.Services.AddHttpContextAccessor();

// ---------- HttpClientFactory + Polly (wired but unused by the stub)
builder
    .Services.AddHttpClient(
        "Sleeper",
        client =>
        {
            client.BaseAddress = new Uri("https://api.sleeper.app/");
            client.Timeout = TimeSpan.FromSeconds(10); // hard cap per request
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        }
    )
    // Compose: Timeout (soft), Retry on transient, Circuit-breaker on sustained failures
    .AddPolicyHandler(GetTimeoutPolicy())
    .AddPolicyHandler(GetRetryPolicy())
    .AddPolicyHandler(GetCircuitBreakerPolicy()); // requires Polly

// --- Domain services (stateless/singletons first) ---

// Player search ranker (used by catalog and anywhere scoring occurs)
builder.Services.AddSingleton<IPlayerSearchRanker, FuzzyPlayerSearchRanker>();

// Players catalog (depends on: IHttpClientFactory, IOptions<SleeperStoreOptions>, ILogger, IPlayerSearchRanker)
builder.Services.AddSingleton<SleeperPlayersCatalog>();

// Map interface to same instance of SleeperPlayersCatalog
builder.Services.AddSingleton<IPlayersCatalog>(sp =>
    sp.GetRequiredService<SleeperPlayersCatalog>()
);

// ESPN (feature-flag)
var espnEnabled = builder.Configuration.GetValue("Providers:Espn:Enabled", false);
if (espnEnabled)
{
    builder
        .Services.AddHttpClient("espn")
        .ConfigureHttpClient(
            (sp, http) =>
            {
                var opts = sp.GetRequiredService<IOptions<EspnOptions>>().Value;

                // Prefer HTTP/2 where available
                http.DefaultRequestVersion = HttpVersion.Version20;
                http.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrHigher;

                // Default headers
                http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
                if (!http.DefaultRequestHeaders.Contains("Accept-Encoding"))
                    http.DefaultRequestHeaders.TryAddWithoutValidation(
                        "Accept-Encoding",
                        "gzip, deflate, br"
                    );

                // Let Polly control timeouts; prevent double timeouts
                http.Timeout = Timeout.InfiniteTimeSpan;
            }
        )
        .ConfigurePrimaryHttpMessageHandler(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<EspnOptions>>().Value;
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = System.Net.DecompressionMethods.All,
                CookieContainer = new CookieContainer(),
            };

            // we call lm-api-reads.fantasy.espn.com; scope cookies to ALL *.espn.com
            var cookieDomain = ".espn.com";
            if (!string.IsNullOrWhiteSpace(opts.EspnS2))
            {
                var c = new Cookie("espn_s2", opts.EspnS2)
                {
                    Domain = cookieDomain,
                    Path = "/",
                    HttpOnly = true,
                    Secure = true,
                };
                handler.CookieContainer.Add(c);
            }

            if (!string.IsNullOrWhiteSpace(opts.Swid))
            {
                var c = new Cookie("SWID", opts.Swid)
                {
                    Domain = cookieDomain,
                    Path = "/",
                    HttpOnly = true,
                    Secure = true,
                };
                handler.CookieContainer.Add(c);
            }

            // ---- VERIFY: log what will be sent to the ACTUAL host (masked) ----
            try
            {
                var logger = sp.GetRequiredService<ILogger<Program>>();
                var verifyUri = new Uri("https://lm-api-reads.fantasy.espn.com");
                var header = handler.CookieContainer.GetCookieHeader(verifyUri);
                // Mask the values for safety
                string Mask(string? v) =>
                    string.IsNullOrEmpty(v)
                        ? "(null)"
                        : (v.Length <= 6 ? "***" : $"{v[..3]}…{v[^3..]}");
                var maskedS2 = Mask(opts.EspnS2);
                var maskedSwid = string.IsNullOrWhiteSpace(opts.Swid) ? "(null)" : "{…}";
                logger.LogInformation(
                    "ESPN cookies configured: s2={S2}, swid={SWID}; header for {Host}: {Header}",
                    maskedS2,
                    maskedSwid,
                    verifyUri.Host,
                    string.IsNullOrEmpty(header) ? "(none)" : "(present)"
                );
            }
            catch
            {
                /* ignore */
            }

            return handler;
        })
        // Resilience: choose 10s per request via Polly (not HttpClient.Timeout)
        .AddPolicyHandler(Policy.TimeoutAsync<HttpResponseMessage>(TimeSpan.FromSeconds(10)))
        .AddPolicyHandler(
            HttpPolicyExtensions
                .HandleTransientHttpError()
                .WaitAndRetryAsync(3, retry => TimeSpan.FromMilliseconds(200 * (retry + 1)))
        )
        .AddPolicyHandler(
            HttpPolicyExtensions
                .HandleTransientHttpError()
                .CircuitBreakerAsync(5, TimeSpan.FromSeconds(30))
        );

    builder.Services.AddTransient<IEspnClient, EspnApiClient>(); // your HTTP client
    builder.Services.AddTransient<IEspnPlayerMapper, EspnPlayerMapper>(); // ESPN ref -> internal
    builder.Services.AddTransient<IFantasyProvider, EspnProvider>(); // the provider
    builder.Services.AddTransient<EspnProvider>();
}

// --- Providers (registered after their prerequisites) ---
// Sleeper provider (if you have a concrete type)
builder.Services.AddTransient<IFantasyProvider, SleeperProvider>();
builder.Services.AddTransient<SleeperProvider>();
builder.Services.AddTransient<ITrendingSignalSource, SleeperTrendingSignalSource>();
builder.Services.AddSingleton<ITrendingClock, SystemTrendingClock>();
// Cached Sleeper trending signal (holds the in-memory cache).
builder.Services.AddSingleton<TrendingPlayersService>(sp =>
    new TrendingPlayersService(
        sp.GetRequiredService<ITrendingSignalSource>(),
        sp.GetRequiredService<IPlayersCatalog>(),
        sp.GetRequiredService<IOptions<TrendingCacheOptions>>().Value,
        sp.GetRequiredService<ITrendingClock>()
    )
);
// Cross-league roster snapshot, shared by both ownership readers.
builder.Services.AddTransient<ILeagueRosterSnapshots, LeagueRosterSnapshots>();
builder.Services.AddSingleton<ITrendingPlayersService>(sp =>
    new OwnershipEnrichingTrendingPlayersService(
        sp.GetRequiredService<TrendingPlayersService>(),
        sp.GetRequiredService<ILeagueRosterSnapshots>(),
        sp.GetRequiredService<ITrendingClock>()
    )
);

builder.Services.AddHostedService<PlayersCatalogWarmupHostedService>();

// Player resolution and crosswalk (depend on catalog)
builder.Services.AddSingleton<IPlayerResolver, SleeperPlayerResolver>();
builder.Services.AddSingleton<IPlayerIdCrosswalk, SleeperBackedPlayerIdCrosswalk>();

// Options
builder.Services.Configure<LeaguesOptions>(builder.Configuration.GetSection("Leagues"));

// Identity-aware ownership: MyTeams config (Sleeper handle/id; ESPN identity derives from Espn.Swid).
builder.Services.Configure<MyTeamsOptions>(builder.Configuration.GetSection("MyTeams"));
builder.Services.AddSingleton<IMyTeamIdentity, MyTeamIdentity>();

// Typed client bound to named "Sleeper"
builder.Services.AddHttpClient<SleeperApiClient>("Sleeper");

// Validators
builder.Services.AddSingleton<ILeagueValidator, LeagueIdValidator>();
builder.Services.AddSingleton<IProviderValidator, ProviderValidator>();
builder.Services.AddSingleton<IWeekValidator, WeekValidator>();
builder.Services.AddSingleton<IPlayerIdValidator, PlayerIdValidator>();

// Provider resolver (ESPN or Sleeper)
builder.Services.AddSingleton<IProviderResolver, ProviderResolver>();

// Player ownership service (depends on: IPlayersCatalog, IProviderResolver, IPlayerIdCrosswalk, IPlayerResolver)
builder.Services.AddTransient<IPlayerOwnershipService, PlayerOwnershipService>();

var app = builder.Build();

app.UseHttpLogging();
app.UseGlobalProblemDetails();
app.UseCors(DevCors);

// ---------- Middleware
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    // Admin: players catalog status
    app.MapGet(
            "/api/admin/players/status",
            async Task<IResult> ([FromServices] IPlayersCatalog catalog, CancellationToken ct) =>
            {
                var status = await catalog.GetStatusAsync(ct);
                return Results.Ok(status);
            }
        )
        .WithTags("Admin")
        .WithSummary("Players catalog status (dev only)")
        .WithDescription(
            "Returns ETag, last updated timestamp, and total player count from the local catalog."
        );
}

// ---------- Correlation scope: attach traceId to logs + echo in response header
app.Use(
    async (context, next) =>
    {
        // Prefer W3C Activity ID if present; fall back to Http TraceIdentifier
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
        using (app.Logger.BeginScope(new Dictionary<string, object?> { ["traceId"] = traceId }))
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers["X-Trace-Id"] = traceId;
                return Task.CompletedTask;
            });

            await next();
        }
    }
);

// ---------- Endpoints

// Health check
app.MapGet("/api/health", () => Results.Ok(new { status = "ok", time = DateTimeOffset.UtcNow }));

app.MapGet(
        "/api/trending/players",
        async Task<IResult> (
            int? lookbackHours,
            int? limit,
            [FromServices] ITrendingPlayersService trending,
            CancellationToken ct
        ) =>
        {
            var query = TrendingQuery.Normalize(
                new TrendingQuery(lookbackHours ?? 24, limit ?? 25)
            );
            var result = await trending.GetAsync(query, ct);
            return Results.Ok(result);
        }
    )
    .WithName("GetTrendingPlayers")
    .WithSummary("Get cached Sleeper Adds and Drops trending players")
    .Produces<TrendingPlayersDto>(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

app.MapGet(
        "/api/leagues",
        async Task<IResult> (
            [FromServices] IOptions<LeaguesOptions> leaguesOptions,
            [FromServices] IProviderResolver providerResolver,
            [FromServices] ILogger<Program> log,
            CancellationToken ct
        ) =>
        {
            var result = new List<ConfiguredLeagueDto>();

            foreach (var league in leaguesOptions.Value.All)
            {
                // Enrich each configured league via the provider's GetLeague. One bad
                // provider/league must not blank the whole response: on any failure the
                // league stays listed, degraded (name = configured default, season = null).
                var name = league.LeagueName;
                int? season = null;

                try
                {
                    var details = await providerResolver
                        .Resolve(league.Provider)
                        .GetLeagueAsync(league.LeagueId, ct);

                    if (details is not null)
                    {
                        name = details.Name;
                        season = details.Season;
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogWarning(
                        ex,
                        "Could not enrich league {Provider}/{LeagueId}; listing degraded.",
                        league.Provider,
                        league.LeagueId
                    );
                }

                result.Add(
                    new ConfiguredLeagueDto(league.Provider, league.LeagueId, name, season)
                );
            }

            return Results.Ok(result);
        }
    )
    .WithName("GetLeagues")
    .WithSummary("List configured leagues, enriched with display name and season")
    .Produces<IReadOnlyList<ConfiguredLeagueDto>>(StatusCodes.Status200OK);

app.MapGet(
        "/api/leagues/{provider}/{leagueId}",
        async Task<IResult> (
            string provider,
            string leagueId,
            [FromServices] IProviderResolver providerResolver,
            [FromServices] ILeagueValidator validator,
            [FromServices] IProviderValidator providerValidator,
            [FromServices] ILogger<Program> log,
            CancellationToken ct
        ) =>
        {
            validator.ValidateLeagueId(leagueId);
            providerValidator.ValidateProvider(provider);

            var fantasyProvider = providerResolver.Resolve(provider);

            var league = await fantasyProvider.GetLeagueAsync(leagueId, ct);

            if (league is null)
            {
                return NotFoundProblem("League not found", "ResourceNotFoundException");
            }

            log.LogInformation(
                "League retrieved: {LeagueId} - {LeagueName}",
                leagueId,
                league?.Name ?? "(not found)"
            );

            return Results.Ok(league);
        }
    )
    .WithName("GetLeague")
    .WithSummary("Get league details")
    .Produces<LeagueDto>(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status404NotFound);

app.MapGet(
        "/api/leagues/{provider}/{leagueId}/roster",
        async Task<IResult> (
            string provider,
            string leagueId,
            [FromServices] IProviderResolver providerResolver,
            [FromServices] ILeagueValidator validator,
            [FromServices] IProviderValidator providerValidator,
            ILogger<Program> log,
            CancellationToken ct
        ) =>
        {
            validator.ValidateLeagueId(leagueId);
            providerValidator.ValidateProvider(provider);

            var fantasyProvider = providerResolver.Resolve(provider);
            var roster = await fantasyProvider.GetRostersAsync(leagueId, ct);

            if (roster.Teams.Count == 0)
            {
                log.LogWarning("League {LeagueId} has no teams/rosters.", leagueId);
            }

            log.LogInformation(
                "Roster retrieved for league {LeagueId} with {TeamCount} teams",
                roster.LeagueId,
                roster.Teams.Count
            );

            return Results.Ok(roster);
        }
    )
    .WithName("GetRosters")
    .WithSummary("Get league rosters")
    .Produces<RosterDto>(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status404NotFound);

app.MapGet(
        "/api/leagues/{provider}/{leagueId}/waivers",
        async Task<IResult> (
            string provider,
            string leagueId,
            [FromQuery] string? week,
            [FromServices] IProviderResolver providerResolver,
            [FromServices] ILeagueValidator validator,
            [FromServices] IProviderValidator providerValidator,
            [FromServices] IWeekValidator weekValidator,
            [FromServices] ILogger<Program> log,
            CancellationToken ct
        ) =>
        {
            validator.ValidateLeagueId(leagueId);
            providerValidator.ValidateProvider(provider);
            var validatedWeek = weekValidator.ValidateWeek(week);

            var fantasyProvider = providerResolver.Resolve(provider);

            var waivers = await fantasyProvider.GetWaiversAsync(leagueId, validatedWeek, ct);
            log.LogInformation(
                "Waivers retrieved for league {LeagueId} (week {Week}) with {Count} entries",
                leagueId,
                validatedWeek,
                waivers.Count
            );

            return Results.Ok(waivers);
        }
    )
    .WithName("GetWaivers")
    .WithSummary("Get waiver results for the (optional) week")
    .Produces<IReadOnlyList<WaiverEntryDto>>(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status404NotFound);

app.MapGet(
        "/api/players/{playerId}/ownership",
        async Task<IResult> (
            string playerId,
            [FromServices] IPlayerOwnershipService ownership,
            [FromServices] IPlayerIdValidator playerIdValidator,
            CancellationToken ct
        ) =>
        {
            playerIdValidator.ValidatePlayerId(playerId);

            var results = await ownership.GetOwnershipAsync(playerId, ct);

            return Results.Ok(results);
        }
    )
    .WithName("GetPlayerOwnership")
    .WithSummary("Returns where a given player is rostered across configured leagues/providers")
    .Produces<PlayerOwnershipDto>(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status400BadRequest);

app.MapGet(
        "/api/players/{playerId}",
        async Task<IResult> (
            string playerId,
            [FromServices] IPlayersCatalog catalog,
            [FromServices] IPlayerIdValidator playerIdValidator,
            CancellationToken ct
        ) =>
        {
            playerIdValidator.ValidatePlayerId(playerId);

            var detail = await catalog.GetPlayerAsync(playerId, ct);

            return detail is null
                ? NotFoundProblem("Player not found", "ResourceNotFoundException")
                : Results.Ok(detail);
        }
    )
    .WithName("GetPlayer")
    .WithSummary("Get player detail by id")
    .Produces<PlayerDetail>(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status404NotFound);

app.MapGet(
        "/api/players/suggest",
        async Task<IResult> (
            string q,
            int? limit,
            [FromServices] IPlayersCatalog catalog,
            CancellationToken ct
        ) =>
        {
            if (string.IsNullOrWhiteSpace(q))
            {
                return Results.Ok(Array.Empty<PlayerLite>());
            }

            var results = await catalog.SearchByNameAsync(q, limit ?? 10, ct);
            return Results.Ok(results);
        }
    )
    .WithName("SuggestPlayers")
    .WithSummary("Lightweight player search from cached catalog")
    .Produces<IReadOnlyList<PlayerLite>>(StatusCodes.Status200OK);

app.Run();

static IResult NotFoundProblem(string detail, string errorType) =>
    Results.Problem(
        title: "Resource not found",
        detail: detail,
        statusCode: StatusCodes.Status404NotFound,
        extensions: new Dictionary<string, object?> { ["errorType"] = errorType }
    );

static IAsyncPolicy<HttpResponseMessage> GetRetryPolicy()
{
    // Basic exponential backoff for transient failures
    return HttpPolicyExtensions
        .HandleTransientHttpError() // 5xx, 408, network failures
        .OrResult(msg => msg.StatusCode == HttpStatusCode.TooManyRequests)
        .WaitAndRetryAsync(
            3,
            retryAttempt => TimeSpan.FromMilliseconds(200 * Math.Pow(2, retryAttempt))
        );
}

static IAsyncPolicy<HttpResponseMessage> GetTimeoutPolicy()
{
    // Additional soft timeout (client.Timeout is a hard cap)
    return Policy.TimeoutAsync<HttpResponseMessage>(TimeSpan.FromSeconds(5));
}

static IAsyncPolicy<HttpResponseMessage> GetCircuitBreakerPolicy()
{
    // Break after 5 consecutive failures, for 30s
    return HttpPolicyExtensions
        .HandleTransientHttpError()
        .CircuitBreakerAsync(5, TimeSpan.FromSeconds(30));
}

public partial class Program { }
