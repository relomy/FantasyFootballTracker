using System.Net;
using System.Text;

namespace FantasyFootball.Api.Tests;

/// <summary>
/// The "espn-schedule" HTTP client of the API test host: ESPN's public pro-team schedule, or the
/// <see cref="Status"/> an outage answers. Without a <see cref="Json"/> payload it answers 404.
/// </summary>
public sealed class EspnScheduleStub : HttpMessageHandler
{
    private int _requests;

    public string? Json { get; set; }

    /// <summary>When set, every read answers this status, as an outage does.</summary>
    public HttpStatusCode? Status { get; set; }

    /// <summary>The reads served, retries included.</summary>
    public int Requests => _requests;

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        Interlocked.Increment(ref _requests);
        var (status, json) = (Status, Json) switch
        {
            ({ } s, _) => (s, "{}"),
            (_, { } j) => (HttpStatusCode.OK, j),
            _ => (HttpStatusCode.NotFound, "{}"),
        };
        return Task.FromResult(
            new HttpResponseMessage(status)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            }
        );
    }
}
