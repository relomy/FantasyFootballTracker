using System.Net.Http;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Identity;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests.Identity;

// docs/adr/0005: a configured Sleeper handle is resolved once to a user_id (GET /v1/user/{handle});
// a numeric value is already a user_id and costs no lookup. Handles/ids here are made up.
public sealed class MyTeamIdentityTests
{
    private const string UserLookupBody = """
        { "user_id":"1000000000000000001", "username":"made_up_handle", "display_name":"Some Name",
          "avatar":null, "is_bot":false }
        """;

    private static (MyTeamIdentity sut, StubHttpMessageHandler stub, HttpClient http) Build(
        string? sleeper,
        string? swid = null,
        TimeProvider? clock = null
    )
    {
        var stub = new StubHttpMessageHandler();
        var http = new HttpClient(stub) { BaseAddress = new Uri("https://api.sleeper.app/") };
        var sut = new MyTeamIdentity(
            Options.Create(new MyTeamsOptions { Sleeper = sleeper }),
            Options.Create(new EspnOptions { EspnS2 = "x", Swid = swid ?? "" }),
            new FakeFactory(http),
            NullLoggerFactory.Instance,
            clock ?? TimeProvider.System
        );
        return (sut, stub, http);
    }

    [Fact]
    public async Task Numeric_sleeper_value_is_used_as_is_without_a_lookup()
    {
        var (sut, stub, http) = Build("1000000000000000001");
        using var _ = http;

        Assert.Equal("1000000000000000001", await sut.GetIdentityTokenAsync("sleeper"));
        Assert.Empty(stub.RequestedPaths);
    }

    [Fact]
    public async Task Handle_resolves_to_user_id_once_and_is_cached()
    {
        var (sut, stub, http) = Build("made_up_handle");
        using var _ = http;
        stub.AddJson("v1/user/made_up_handle", UserLookupBody);

        Assert.Equal("1000000000000000001", await sut.GetIdentityTokenAsync("sleeper"));
        Assert.Equal("1000000000000000001", await sut.GetIdentityTokenAsync("SLEEPER"));
        Assert.Single(stub.RequestedPaths);
    }

    [Fact]
    public async Task Failed_lookup_yields_no_identity_and_is_retried_later()
    {
        var clock = new FakeClock();
        var (sut, stub, http) = Build("made_up_handle", clock: clock);
        using var _ = http;

        // Nothing stubbed yet: the lookup 404s, which reads as no identity (not cached as a user).
        Assert.Null(await sut.GetIdentityTokenAsync("sleeper"));

        stub.AddJson("v1/user/made_up_handle", UserLookupBody);
        Assert.Null(await sut.GetIdentityTokenAsync("sleeper")); // still inside the retry window
        clock.Advance(MyTeamIdentity.RetryAfter);
        Assert.Equal("1000000000000000001", await sut.GetIdentityTokenAsync("sleeper"));
        Assert.Equal(2, stub.RequestedPaths.Count);
    }

    [Fact]
    public async Task Handle_is_escaped_in_the_lookup_path()
    {
        var (sut, stub, http) = Build("a/b?c");
        using var _ = http;

        Assert.Null(await sut.GetIdentityTokenAsync("sleeper"));
        Assert.Equal("v1/user/a%2Fb%3Fc", Assert.Single(stub.RequestedPaths));
    }

    [Fact]
    public async Task Unconfigured_sleeper_and_espn_swid_behave_as_before()
    {
        var (sut, stub, http) = Build(sleeper: " ", swid: " {abc} ");
        using var _ = http;

        Assert.Null(await sut.GetIdentityTokenAsync("sleeper"));
        Assert.Equal("{abc}", await sut.GetIdentityTokenAsync("espn"));
        Assert.Null(await sut.GetIdentityTokenAsync("yahoo"));
        Assert.Empty(stub.RequestedPaths);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{ "user_id":"  " }""")]
    [InlineData("""{ "username":"made_up_handle" }""")]
    public async Task A_200_without_a_usable_user_id_reads_as_no_identity(string body)
    {
        var (sut, stub, http) = Build("made_up_handle");
        using var _ = http;
        stub.AddJson("v1/user/made_up_handle", body);

        Assert.Null(await sut.GetIdentityTokenAsync("sleeper"));
    }

    [Fact]
    public async Task A_server_error_reads_as_no_identity()
    {
        var (sut, stub, http) = Build("made_up_handle");
        using var _ = http;
        stub.AddJson(
            "v1/user/made_up_handle",
            "oops",
            System.Net.HttpStatusCode.InternalServerError
        );

        Assert.Null(await sut.GetIdentityTokenAsync("sleeper"));
    }

    [Fact]
    public async Task A_malformed_body_reads_as_no_identity()
    {
        var (sut, stub, http) = Build("made_up_handle");
        using var _ = http;
        stub.AddJson("v1/user/made_up_handle", "<html>not json</html>");

        Assert.Null(await sut.GetIdentityTokenAsync("sleeper"));
    }

    [Fact]
    public async Task An_http_timeout_reads_as_no_identity()
    {
        // HttpClient surfaces its own timeout as a TaskCanceledException while the caller's token
        // is still live.
        var (sut, http, _) = BuildWith(new TaskCanceledException("timeout"));
        using var _ = http;

        Assert.Null(await sut.GetIdentityTokenAsync("sleeper"));
    }

    [Fact]
    public async Task Caller_cancellation_still_propagates()
    {
        var (sut, http, _) = BuildWith(new TaskCanceledException("cancelled"));
        using var _ = http;
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            sut.GetIdentityTokenAsync("sleeper", cts.Token)
        );
    }

    [Fact]
    public async Task Repeated_calls_after_a_failed_lookup_do_not_hit_the_network_again()
    {
        var (sut, stub, http) = Build("made_up_handle");
        using var _ = http;

        // Each ownership request asks per league and per team: a bad handle must not hammer Sleeper.
        for (var i = 0; i < 5; i++)
            Assert.Null(await sut.GetIdentityTokenAsync("sleeper"));

        Assert.Single(stub.RequestedPaths);
    }

    private static (MyTeamIdentity sut, HttpClient http, HttpMessageHandler handler) BuildWith(
        Exception ex
    )
    {
        var handler = new ThrowingHandler(ex);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.sleeper.app/") };
        var sut = new MyTeamIdentity(
            Options.Create(new MyTeamsOptions { Sleeper = "made_up_handle" }),
            Options.Create(new EspnOptions { EspnS2 = "x", Swid = "" }),
            new FakeFactory(http),
            NullLoggerFactory.Instance,
            TimeProvider.System
        );
        return (sut, http, handler);
    }

    private sealed class FakeFactory(HttpClient http) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => http;
    }

    private sealed class FakeClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class ThrowingHandler(Exception ex) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromException<HttpResponseMessage>(ex);
    }
}
