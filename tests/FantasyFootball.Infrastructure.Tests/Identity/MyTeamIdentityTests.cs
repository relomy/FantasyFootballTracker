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
        string? swid = null
    )
    {
        var stub = new StubHttpMessageHandler();
        var http = new HttpClient(stub) { BaseAddress = new Uri("https://api.sleeper.app/") };
        var api = new SleeperApiClient(http, NullLogger<SleeperApiClient>.Instance);
        var sut = new MyTeamIdentity(
            Options.Create(new MyTeamsOptions { Sleeper = sleeper }),
            Options.Create(new EspnOptions { EspnS2 = "x", Swid = swid ?? "" }),
            api,
            NullLogger<MyTeamIdentity>.Instance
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
        var (sut, stub, http) = Build("made_up_handle");
        using var _ = http;

        // Nothing stubbed yet: the lookup 404s, which reads as no identity (not cached).
        Assert.Null(await sut.GetIdentityTokenAsync("sleeper"));

        stub.AddJson("v1/user/made_up_handle", UserLookupBody);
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
}
