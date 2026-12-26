using System.Net;
using System.Net.Sockets;
using System.Text;

namespace FantasyFootball.Infrastructure.Tests.Scripts;

/// <summary>
/// The script as a user runs it: its own process, in a directory whose appsettings.json points at
/// a local stub of Sleeper.
/// </summary>
public sealed class SleeperLeaguesScriptTests : IClassFixture<SleeperLeaguesScript>, IDisposable
{
    private const string UserId = "1000000000000000901";
    private const string LeaguesPath = $"/v1/user/{UserId}/leagues/nfl/2026";

    private readonly SleeperLeaguesScript _script;
    private readonly HttpListener _stub = new();
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("sleeper-script-");

    // Any path not listed here answers 404.
    private readonly Dictionary<string, (HttpStatusCode Status, string Body)> _routes = new()
    {
        ["/v1/user/someone"] = (HttpStatusCode.OK, $$"""{ "user_id": "{{UserId}}" }"""),
        ["/v1/state/nfl"] = (
            HttpStatusCode.OK,
            """{ "season_type": "regular", "league_season": "2026" }"""
        ),
    };

    public SleeperLeaguesScriptTests(SleeperLeaguesScript script)
    {
        _script = script;

        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var address = $"http://127.0.0.1:{((IPEndPoint)probe.LocalEndpoint).Port}/";
        probe.Stop();

        _stub.Prefixes.Add(address);
        _stub.Start();
        _ = ServeAsync();

        var api = _directory.CreateSubdirectory("FantasyFootball.Api");
        File.WriteAllText(
            Path.Combine(api.FullName, "appsettings.json"),
            $$"""{ "ExternalApis": { "SleeperBaseUrl": "{{address}}" } }"""
        );
    }

    public void Dispose()
    {
        _stub.Close();
        _directory.Delete(recursive: true);
    }

    [Fact]
    public async Task Prints_one_tab_separated_line_per_league()
    {
        _routes[LeaguesPath] = (
            HttpStatusCode.OK,
            """
            [
              { "league_id": "1000000000000000902", "name": "Alpha", "season": "2026", "sport": "nfl" },
              { "league_id": "1000000000000000903", "name": "Beta", "season": "2026", "sport": "nfl" }
            ]
            """
        );

        var run = await RunAsync("someone");

        Assert.Equal((0, "1000000000000000902\tAlpha\n1000000000000000903\tBeta\n", ""), run);
    }

    [Fact]
    public async Task Says_so_when_the_user_has_no_leagues()
    {
        _routes[LeaguesPath] = (HttpStatusCode.OK, "[]");

        var run = await RunAsync("someone");

        Assert.Equal((0, "", "'someone' has no leagues for the 2026 season.\n"), run);
    }

    [Fact]
    public async Task Fails_for_an_unknown_user()
    {
        var run = await RunAsync("nobody");

        Assert.Equal((1, "", "error: Sleeper has no user 'nobody'.\n"), run);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Fails_in_one_line_when_the_api_fails(HttpStatusCode status)
    {
        _routes[LeaguesPath] = (status, "null");

        var (exitCode, stdout, stderr) = await RunAsync("someone");

        Assert.Equal((1, ""), (exitCode, stdout));
        // One line, so no stack trace.
        var line = Assert.Single(stderr.Split('\n', StringSplitOptions.RemoveEmptyEntries));
        Assert.StartsWith("error: league lookup failed: ", line, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData()]
    [InlineData("")]
    [InlineData("--help")]
    [InlineData("someone", "extra")]
    public async Task Rejects_bad_arguments(params string[] args)
    {
        var run = await RunAsync(args);

        Assert.Equal((2, "", "usage: sleeper-leagues.cs <username-or-user-id>\n"), run);
    }

    private Task<(int ExitCode, string Stdout, string Stderr)> RunAsync(params string[] args) =>
        _script.RunAsync(_directory.FullName, args);

    private async Task ServeAsync()
    {
        while (_stub.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _stub.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                return; // the test closed the listener
            }

            var (status, body) = _routes.GetValueOrDefault(
                context.Request.Url?.AbsolutePath ?? "",
                (HttpStatusCode.NotFound, "null")
            );
            context.Response.StatusCode = (int)status;
            context.Response.ContentType = "application/json";
            context.Response.Close(Encoding.UTF8.GetBytes(body), willBlock: false);
        }
    }
}
