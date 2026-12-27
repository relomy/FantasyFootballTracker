using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ComplexityRatchet.Tests;

/// <summary>
/// A throwaway project with its own package feed and audit source, so the NuGet audit policy can be
/// tried against a known advisory without any vulnerable package entering the app. It is built under
/// the test output folder, inside the repo, so Directory.Build.props and NuGetAudit.props apply to
/// it as they do to the solution. The fake packages restore into the fixture's own folder.
/// </summary>
public sealed class AuditFixture : IDisposable
{
    private const string Version = "1.0.0";
    private readonly HttpListener listener = new();
    private readonly Dictionary<string, string> documents = [];
    private readonly string baseUrl;

    public AuditFixture()
    {
        // A port freed by FreePort can be taken by a parallel fixture before Start, so retry.
        baseUrl = "";
        var attempt = 0;
        var started = false;
        while (!started)
        {
            attempt++;
            var url = $"http://localhost:{FreePort()}/";
            baseUrl = url;
            listener.Prefixes.Clear();
            listener.Prefixes.Add(url);
            try
            {
                listener.Start();
                started = true;
            }
            catch (HttpListenerException) when (attempt < 5)
            {
                listener.Prefixes.Clear();
            }
        }
        _ = Task.Run(ServeAsync);
        Directory.CreateDirectory(Feed);
    }

    public string Root { get; } =
        Path.Combine(AppContext.BaseDirectory, $"audit-canary-{Guid.NewGuid():N}");

    private string Feed => Path.Combine(Root, "feed");

    public void Dispose()
    {
        listener.Close();
        Directory.Delete(Root, recursive: true);
    }

    public void AddPackage(string id, string? dependsOn = null)
    {
        var dependency = dependsOn is null
            ? ""
            : $"<dependency id=\"{dependsOn}\" version=\"{Version}\" />";
        using var package = ZipFile.Open(
            Path.Combine(Feed, $"{id}.{Version}.nupkg"),
            ZipArchiveMode.Create
        );
        using var nuspec = new StreamWriter(package.CreateEntry($"{id}.nuspec").Open());
        nuspec.Write(
            $"""
            <?xml version="1.0"?>
            <package>
              <metadata>
                <id>{id}</id>
                <version>{Version}</version>
                <authors>canary</authors>
                <description>canary</description>
                <dependencies>{dependency}</dependencies>
              </metadata>
            </package>
            """
        );
    }

    /// <summary>Publishes a source with vulnerability data: one advisory per package given.</summary>
    public void PublishAdvisories(params (string Id, Severity Severity)[] advisories)
    {
        var entries = advisories.Select(a => $$"""
            "{{a.Id.ToLowerInvariant()}}": [{
              "url": "https://github.com/advisories/GHSA-canary",
              "severity": {{(int)a.Severity}},
              "versions": "(, 2.0.0)"
            }]
            """
        );
        documents["/page.json"] = "{" + string.Join(",", entries) + "}";
        documents["/vulnerabilities.json"] = $$"""
            [{"@name": "base", "@id": "{{baseUrl}}page.json", "@updated": "2026-01-01T00:00:00Z"}]
            """;
        PublishServiceIndex(
            $$"""{"@id": "{{baseUrl}}vulnerabilities.json", "@type": "VulnerabilityInfo/6.7.0"}"""
        );
    }

    /// <summary>Publishes a source that answers, but offers no vulnerability data.</summary>
    public void PublishSourceWithoutAuditData() => PublishServiceIndex("");

    /// <summary>Stops the audit source, leaving its address refusing connections.</summary>
    public void TakeAuditSourceOffline() => listener.Stop();

    /// <summary>Writes a project referencing <paramref name="packageId"/>; returns its path.</summary>
    public string WriteProject(string packageId)
    {
        File.WriteAllText(
            Path.Combine(Root, "nuget.config"),
            $"""
            <configuration>
              <packageSources>
                <clear />
                <add key="canary-feed" value="feed" />
              </packageSources>
              <auditSources>
                <clear />
                <add key="canary-audit" value="{baseUrl}index.json" allowInsecureConnections="true" />
              </auditSources>
            </configuration>
            """
        );
        File.WriteAllText(
            Path.Combine(Root, "Canary.csproj"),
            $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="{packageId}" Version="{Version}" />
              </ItemGroup>
            </Project>
            """
        );
        return "Canary.csproj";
    }

    public (int ExitCode, string Output) Dotnet(params string[] arguments)
    {
        // The repo's analyzers are not in the fixture's feed; they come from the packages folder
        // that this test run itself restored into.
        var result = ProcessRunner.Run(
            Root,
            "dotnet",
            [
                .. arguments,
                $"-p:RestorePackagesPath={Path.Combine(Root, "packages")}",
                $"-p:RestoreAdditionalProjectFallbackFolders={GlobalPackagesFolder()}",
            ],
            new Dictionary<string, string>
            {
                ["NUGET_HTTP_CACHE_PATH"] = Path.Combine(Root, $"http-{Guid.NewGuid():N}"),
            }
        );
        return (result.ExitCode, result.Stdout + result.Stderr);
    }

    /// <summary>The restore scripts/verify-backend.sh runs: forced, with an empty HTTP cache.</summary>
    public (int ExitCode, string Output) Restore() => Dotnet("restore", "Canary.csproj", "--force");

    private static string GlobalPackagesFolder() =>
        Environment.GetEnvironmentVariable("NUGET_PACKAGES")
        ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".nuget",
            "packages"
        );

    private void PublishServiceIndex(string resources) =>
        documents["/index.json"] = $$"""{"version": "3.0.0", "resources": [{{resources}}]}""";

    private async Task ServeAsync()
    {
        while (listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                return;
            }

            var found = documents.TryGetValue(context.Request.Url!.AbsolutePath, out var body);
            context.Response.StatusCode = found ? 200 : 404;
            context.Response.ContentType = "application/json";
            context.Response.Close(Encoding.UTF8.GetBytes(body ?? ""), willBlock: true);
        }
    }

    private static int FreePort()
    {
        using var socket = new TcpListener(IPAddress.Loopback, 0);
        socket.Start();
        return ((IPEndPoint)socket.LocalEndpoint).Port;
    }
}

/// <summary>Severities as NuGet's vulnerability data numbers them.</summary>
public enum Severity
{
    Low = 0,
    Moderate = 1,
    High = 2,
    Critical = 3,
}
