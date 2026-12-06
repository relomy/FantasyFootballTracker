using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace FantasyFootball.Infrastructure.Tests.Http;

/// <summary>Returns predefined JSON bodies for request paths.</summary>
internal sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly Dictionary<string, Func<HttpRequestMessage, HttpResponseMessage>> _map = new();

    public List<string> RequestedPaths { get; } = [];

    /// <summary>Each request's <c>X-Fantasy-Filter</c> header, in request order.</summary>
    public List<string> FantasyFilters { get; } = [];

    /// <summary>When set, every response waits for this task, so a test can hold a request in flight.</summary>
    public Task? ResponseGate { get; set; }

    public void AddJson(
        string path,
        string json,
        HttpStatusCode status = HttpStatusCode.OK,
        string? etag = null
    )
    {
        // Fresh message per request so a route can be hit more than once.
        _map[path] = _ =>
        {
            var msg = new HttpResponseMessage(status)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
            };
            if (!string.IsNullOrWhiteSpace(etag))
            {
                msg.Headers.ETag = new System.Net.Http.Headers.EntityTagHeaderValue(etag);
            }
            return msg;
        };
    }

    /// <summary>Answers <paramref name="path"/> from the request, e.g. its headers.</summary>
    public void AddResponder(string path, Func<HttpRequestMessage, HttpResponseMessage> respond) =>
        _map[path] = respond;

    public void AddNotModified(string path, string etag)
    {
        _map[path] = _ =>
        {
            var msg = new HttpResponseMessage(HttpStatusCode.NotModified);
            msg.Headers.ETag = new System.Net.Http.Headers.EntityTagHeaderValue(etag);
            return msg;
        };
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var key = request.RequestUri!.PathAndQuery.TrimStart('/');
        lock (RequestedPaths)
        {
            RequestedPaths.Add(key);
            if (request.Headers.TryGetValues("X-Fantasy-Filter", out var filters))
                FantasyFilters.AddRange(filters);
        }

        if (ResponseGate is { } gate)
        {
            await gate.WaitAsync(cancellationToken);
        }

        if (_map.TryGetValue(key, out var resp))
        {
            return resp(request);
        }

        var pathOnly = request.RequestUri.AbsolutePath.TrimStart('/');
        if (_map.TryGetValue(pathOnly, out resp))
        {
            return resp(request);
        }
        return new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent($"No stubbed response for {key}"),
        };
    }
}
