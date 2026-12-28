using System.Diagnostics.CodeAnalysis;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Infrastructure.Providers.Espn;
using Microsoft.Extensions.Caching.Memory;

namespace FantasyFootball.Infrastructure.Tests;

/// <summary>
/// League metadata over a stand-in client, a fresh memory cache and its own temp directory, so a
/// test never reads another test's cache file. The directories go when the test process exits.
/// </summary>
internal static class EspnTestMetadata
{
    private static readonly string Root = Path.Combine(
        Path.GetTempPath(),
        $"espn-metadata-tests-{Environment.ProcessId}"
    );

    static EspnTestMetadata() =>
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        };

    [SuppressMessage(
        "Reliability",
        "CA2000",
        Justification = "Lives until the test process exits."
    )]
    public static EspnLeagueMetadata Over(IEspnClient client) =>
        new(
            client,
            new MemoryCache(new MemoryCacheOptions()),
            new DirectoryPaths(Path.Combine(Root, Guid.NewGuid().ToString("N")))
        );

    private sealed class DirectoryPaths(string dir) : IAppDataPathProvider
    {
        public string GetDataDirectory() => dir;
    }
}
