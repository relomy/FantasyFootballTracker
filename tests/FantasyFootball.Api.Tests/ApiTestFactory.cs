using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using FantasyFootball.Api.Tests.TestLogging;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.Trending;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Players;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Providers.FantasyFootballers;
using FantasyFootball.Infrastructure.Providers.FantasyPros;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Api.Tests;

public sealed partial class ApiTestFactory : WebApplicationFactory<Program>
{
    public FakeSleeperProvider SleeperProvider { get; } = new();
    public FakeTrendingPlayersService TrendingService { get; } = new();

    /// <summary>The stubbed Sleeper API the real Sleeper waiver status lookup reads.</summary>
    public SleeperApiStub SleeperApi { get; } = new(TestPlayers.Json);

    /// <summary>The stubbed FantasyPros API the real Waiver ranks module reads.</summary>
    public FantasyProsStub FantasyPros { get; } = new();

    /// <summary>The stubbed Fantasy Footballers page the real Waiver ranks module reads.</summary>
    public FantasyFootballersStub FantasyFootballers { get; } = new();

    /// <summary>
    /// ESPN team rosters served through the real <see cref="EspnProvider"/> and player mapper, so
    /// ESPN ids map through the catalog crosswalk. Null keeps "espn" unresolvable, as
    /// LeaguesApiTests expects.
    /// </summary>
    public IReadOnlyList<EspnTeamRoster>? EspnRosters { get; set; }

    /// <summary>
    /// ESPN's public pro-team schedule as the stubbed "espn-schedule" client serves it, so the
    /// Sleeper kickoff guard runs for real with or without ESPN enabled. Null answers 404.
    /// </summary>
    public EspnScheduleStub EspnSchedule { get; init; } = new();

    /// <summary>
    /// Registers ESPN as production does (Providers:Espn:Enabled), so its waiver status lookup and
    /// game-started signal run for real over the stubbed "espn" HTTP client. Off by default.
    /// </summary>
    public bool EspnEnabled { get; init; }

    /// <summary>Keeps the real resolver.</summary>
    public bool UseRealResolver { get; init; }

    /// <summary>
    /// The ESPN league pool the stubbed "espn" client serves to kona_player_info reads, filtered by
    /// the X-Fantasy-Filter's status and paged by its limit and offset.
    /// </summary>
    public List<EspnPoolPlayer> EspnPoolEntries { get; } = [];

    /// <summary>When set, every kona_player_info read answers this status, as a 401 or outage does.</summary>
    public HttpStatusCode? EspnPoolStatus { get; set; }

    /// <summary>The kona_player_info reads the stubbed "espn" client has served.</summary>
    public int EspnPoolReads => _espnPoolReads;

    private int _espnPoolReads;

    /// <summary>The app's clock: the system clock unless a test supplies its own.</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        // Tests never need config reload, and its file watchers hang a host boot under a macOS
        // sandbox that denies FSEvents.
        builder.UseSetting("hostBuilder:reloadConfigOnChange", "false");
        // A host setting, so Program.cs sees it when it decides whether to register ESPN.
        builder.UseSetting("Providers:Espn:Enabled", EspnEnabled ? "true" : "false");

        builder.ConfigureAppConfiguration(
            (ctx, cfg) =>
            {
                var dict = new Dictionary<string, string?>
                {
                    // Point the players catalog at an isolated, uncompressed on-disk cache.
                    // NOTE: the app binds SleeperStoreOptions from the "PlayersStore" section
                    // (see Program.cs), so these keys must use that prefix — not "Sleeper".
                    ["PlayersStore:Directory"] = Path.Combine(
                        Path.GetTempPath(),
                        "fftracker-tests",
                        Guid.NewGuid().ToString("N")
                    ),
                    ["PlayersStore:FileName"] = "players-nfl.json",
                    ["PlayersStore:MetaFileName"] = "players-nfl.meta.json",
                    ["PlayersStore:MaxAgeHours"] = "24",
                    ["PlayersStore:Compressed"] = "false",
                    // A developer's user-secret must not reach tests.
                    ["FantasyPros:ApiKey"] = "",
                };
                cfg.AddInMemoryCollection(dict);
            }
        );

        builder.ConfigureLogging(lb =>
        {
            lb.ClearProviders(); // drop console/debug providers in tests
            lb.SetMinimumLevel(LogLevel.Warning);

            lb.AddFilter("Microsoft", LogLevel.Error);
            lb.AddFilter("System", LogLevel.Error);

            lb.AddFilter(
                "Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware",
                LogLevel.None
            );
            lb.AddFilter("GlobalExceptionHandler", LogLevel.None);

            lb.AddFilter("FantasyFootball", LogLevel.Warning);
            lb.AddFilter("FantasyFootball.Infrastructure", LogLevel.Warning);

            // If you *do* want logs captured to xUnit output, add an xUnit provider here instead of ClearProviders.
            // Otherwise leaving it as-is silences almost everything.
        });

        builder.ConfigureTestServices(services =>
        {
            // Ensure directory exists (catalog WarmAsync checks it)
            var sp = services.BuildServiceProvider();
            var sleeperOpts = sp.GetRequiredService<IOptions<SleeperStoreOptions>>().Value;
            Directory.CreateDirectory(sleeperOpts.Directory);

            services.RemoveAll<TimeProvider>();
            services.AddSingleton(Clock);

            // Replace the provider resolver so "sleeper" resolves to a fake provider
            if (!UseRealResolver)
            {
                services.RemoveAll<IProviderResolver>();
                services.AddSingleton<IProviderResolver>(sp => new FakeResolver(
                    SleeperProvider,
                    () => EspnRosters is null ? null : CreateEspnProvider(sp, this)
                ));
            }
            services.RemoveAll<ITrendingPlayersService>();
            services.AddSingleton<ITrendingPlayersService>(TrendingService);

            // Replace the named Sleeper HttpClient with a stub: a tiny players payload, and the
            // state, leagues, transactions and schedule the Sleeper waiver status lookup reads.
            services.RemoveAll<IHttpClientFactory>();
            services
                .AddHttpClient("Sleeper")
                .ConfigurePrimaryHttpMessageHandler(() => SleeperApi)
                .SetHandlerLifetime(Timeout.InfiniteTimeSpan);

            services
                .AddHttpClient(FantasyProsFeed.ClientName)
                .ConfigurePrimaryHttpMessageHandler(() => FantasyPros)
                .SetHandlerLifetime(Timeout.InfiniteTimeSpan);

            services
                .AddHttpClient(FantasyFootballersFeed.ClientName)
                .ConfigurePrimaryHttpMessageHandler(() => FantasyFootballers)
                .SetHandlerLifetime(Timeout.InfiniteTimeSpan);

            // 2) Optional: seed on-disk files to avoid any I/O surprises (catalog will happily load from disk).
            var payloadPath = Path.Combine(sleeperOpts.Directory, sleeperOpts.FileName);
            var metaPath = Path.Combine(sleeperOpts.Directory, sleeperOpts.MetaFileName);
            File.WriteAllText(payloadPath, TestPlayers.Json);
            File.WriteAllText(
                metaPath,
                JsonSerializer.Serialize(
                    new
                    {
                        Etag = "\"test-etag\"",
                        LastUpdatedUtc = DateTimeOffset.UtcNow,
                        FormatVersion = 1,
                    }
                )
            );

            // 3) The "espn" client never leaves the process: it serves kona_player_info from
            // EspnPoolEntries and 404s everything else.
            services
                .AddHttpClient("espn")
                .ConfigurePrimaryHttpMessageHandler(() => new EspnPoolHandler(this));

            // The kickoff guard's own client never leaves the process either.
            services
                .AddHttpClient(EspnProTeamScheduleReader.ClientName)
                .ConfigurePrimaryHttpMessageHandler(() => EspnSchedule)
                .SetHandlerLifetime(Timeout.InfiniteTimeSpan);
        });
    }

    private static EspnProvider CreateEspnProvider(IServiceProvider sp, ApiTestFactory factory)
    {
        var client = new FakeEspnClient(factory);
        return new(
            client,
            new EspnLeagueMetadata(
                client,
                sp.GetRequiredService<IMemoryCache>(),
                sp.GetRequiredService<IAppDataPathProvider>()
            ),
            Options.Create(new EspnOptions { EspnS2 = "", Swid = "" }),
            new EspnPlayerMapper(
                sp.GetRequiredService<IPlayerIdCrosswalk>(),
                sp.GetRequiredService<IPlayerResolver>(),
                NullLogger<EspnPlayerMapper>.Instance
            ),
            new EspnActivityCache(factory.Clock),
            new EspnMatchupReader(
                new NoEspnSchedule(),
                Options.Create(new EspnOptions { EspnS2 = "", Swid = "" }),
                NullLogger<EspnMatchupReader>.Instance
            ),
            PlayoffReader(sp),
            NullLogger<EspnProvider>.Instance
        );
    }

    private sealed class FakeResolver : IProviderResolver
    {
        private readonly IFantasyProvider _sleeper;
        private readonly Func<IFantasyProvider?> _espn;

        public FakeResolver(IFantasyProvider sleeper, Func<IFantasyProvider?> espn)
        {
            _sleeper = sleeper;
            _espn = espn;
        }

        public IFantasyProvider Resolve(string provider)
        {
            // mimic your real resolver semantics
            if (string.Equals(provider, "sleeper", StringComparison.OrdinalIgnoreCase))
            {
                return _sleeper;
            }

            if (
                string.Equals(provider, "espn", StringComparison.OrdinalIgnoreCase)
                && _espn() is { } espn
            )
            {
                return espn;
            }

            throw new ArgumentException($"Unknown provider '{provider}'.", nameof(provider));
        }
    }

    private sealed class FakeEspnClient(ApiTestFactory factory) : IEspnClient
    {
        public Task<EspnLeague> GetLeagueAsync(int season, string leagueId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<EspnTeamRoster>> GetRostersAsync(
            int season,
            string leagueId,
            EspnLeagueView league,
            CancellationToken ct
        ) => Task.FromResult(factory.EspnRosters ?? []);

        public Task<List<EspnTransaction>> GetWaiversAsync(
            int season,
            string leagueId,
            int? scoringPeriodId,
            CancellationToken ct
        ) => throw new NotSupportedException();

        public Task<EspnLeagueWebsite?> GetLeagueWebsiteAsync(
            int season,
            string leagueId,
            CancellationToken ct
        ) => Task.FromResult<EspnLeagueWebsite?>(new EspnLeagueWebsite());

        // The waiver status lookup reads the pool through the stubbed "espn" HTTP client.
        public Task<IReadOnlyList<EspnPoolPlayer>> GetFreeAgentsAndWaiversAsync(
            int season,
            string leagueId,
            CancellationToken ct
        ) => throw new NotSupportedException();
    }

    public sealed partial class FakeSleeperProvider : IFantasyProvider
    {
        public int? LastWeekRequested { get; private set; }

        /// <summary>The players on team r1 in every league.</summary>
        public List<PlayerDto> RosterPlayers { get; } =
        [new PlayerDto("p1", "Player One", "RB", "SF")];

        /// <summary>Leagues whose roster fetch throws, as a provider outage does (docs/adr/0004).</summary>
        public HashSet<string> FailingLeagues { get; } = new(StringComparer.Ordinal);

        /// <summary>Leagues whose roster carries this unmapped remainder (an Incomplete roster).</summary>
        public Dictionary<string, int> UnmappedRemainders { get; } = new(StringComparer.Ordinal);

        /// <summary>Leagues whose lineup positions are known; any other league's are unknown.</summary>
        public Dictionary<string, IReadOnlySet<string>> LineupPositions { get; } =
            new(StringComparer.Ordinal);

        public Task<IReadOnlySet<string>?> GetLineupPositionsAsync(
            string leagueId,
            CancellationToken ct = default
        ) => Task.FromResult(LineupPositions.GetValueOrDefault(leagueId));

        public Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default)
        {
            if (FailingLeagues.Contains(leagueId))
                throw new ProviderUnavailableException($"roster fetch failed for {leagueId}");

            return Task.FromResult(
                new RosterDto(
                    LeagueId: leagueId,
                    Teams: new[]
                    {
                        new TeamWithPlayersDto(
                            new TeamDto("r1", "Team 1", "Alice")
                            {
                                OwnerIdentityTokens = new[] { "1000000000000000001", "u-alice" },
                            },
                            RosterPlayers.ToArray()
                        ),
                    },
                    UnmappedRemainder: UnmappedRemainders.GetValueOrDefault(leagueId)
                )
            );
        }

        public Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
            string leagueId,
            int? week = null,
            CancellationToken ct = default
        )
        {
            LastWeekRequested = week;
            return Task.FromResult<IReadOnlyList<WaiverEntryDto>>(Array.Empty<WaiverEntryDto>());
        }

        public int? LastActivityWeeksRequested { get; private set; }

        /// <summary>The feed every league answers, unless it is in <see cref="FailingLeagues"/>.</summary>
        public List<ActivityEntryDto> Activity { get; } = [];

        public Task<IReadOnlyList<ActivityEntryDto>> GetActivityAsync(
            string leagueId,
            int weeks = 2,
            CancellationToken ct = default
        )
        {
            LastActivityWeeksRequested = weeks;
            if (FailingLeagues.Contains(leagueId))
                throw new ProviderUnavailableException($"activity fetch failed for {leagueId}");

            return Task.FromResult<IReadOnlyList<ActivityEntryDto>>(Activity.ToArray());
        }
    }

    public sealed class FakeTrendingPlayersService : ITrendingPlayersService
    {
        public TrendingQuery? LastQuery { get; private set; }

        public Task<TrendingPlayersDto> GetAsync(
            TrendingQuery query,
            CancellationToken ct = default
        )
        {
            LastQuery = query;
            var player = new PlayerDetail("p1", "Player One", "RB", "SF");
            var ownership = new OwnershipSummary(
                OwnershipHeadline.OwnedInSome,
                OwnedLeagues: 1,
                CheckedLeagues: 3,
                UnavailableLeagues: 0,
                OwnedIn: new[]
                {
                    new OwnedLeagueRef("sleeper", "L1", "League One", "Team 9", "t9"),
                },
                AvailableIn: new[]
                {
                    AvailableLeagueRef.FreeAgent("sleeper", "L2", "League Two"),
                    AvailableLeagueRef.OnWaivers(
                        "sleeper",
                        "L3",
                        "League Three",
                        DateTimeOffset.Parse("2026-08-18T07:00:00Z", CultureInfo.InvariantCulture)
                    ),
                },
                AsOfUtc: DateTimeOffset.Parse("2026-08-17T11:59:00Z", CultureInfo.InvariantCulture)
            );
            return Task.FromResult(
                new TrendingPlayersDto(
                    query,
                    new TrendingSectionDto(
                        "add",
                        query.LookbackHours,
                        query.Limit,
                        [new TrendingPlayerDto(player, 9, ownership)],
                        DateTimeOffset.Parse("2026-08-17T12:00:00Z", CultureInfo.InvariantCulture),
                        false,
                        false,
                        false,
                        0,
                        null
                    ),
                    new TrendingSectionDto(
                        "drop",
                        query.LookbackHours,
                        query.Limit,
                        [],
                        DateTimeOffset.Parse("2026-08-17T12:00:00Z", CultureInfo.InvariantCulture),
                        true,
                        false,
                        false,
                        0,
                        "Showing stale data."
                    )
                )
            );
        }
    }

    /// <summary>Serves kona_player_info from the factory's pool entries; 404s anything else.</summary>
    private sealed class EspnPoolHandler(ApiTestFactory factory) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.RequestUri?.Query.Contains("view=kona_player_info") != true)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            Interlocked.Increment(ref factory._espnPoolReads);
            if (factory.EspnPoolStatus is { } status)
                return Task.FromResult(new HttpResponseMessage(status));

            // Like ESPN: the entries whose status the filter asks for, one page of them.
            var filter = JsonElement
                .Parse(request.Headers.GetValues("X-Fantasy-Filter").Single())
                .GetProperty("players");
            var statuses = filter
                .GetProperty("filterStatus")
                .GetProperty("value")
                .EnumerateArray()
                .Select(v => v.GetString())
                .ToHashSet();
            var players = factory
                .EspnPoolEntries.Where(e => statuses.Contains(e.Status))
                .Skip(filter.GetProperty("offset").GetInt32())
                .Take(filter.GetProperty("limit").GetInt32());
            return Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        JsonSerializer.Serialize(new { players }),
                        Encoding.UTF8,
                        "application/json"
                    ),
                }
            );
        }
    }
}
