using System.Net.Http;

namespace FantasyFootball.Infrastructure.Tests.Http;

/// <summary>An <see cref="IHttpClientFactory"/> that hands out one fixed client for every name.</summary>
internal sealed class FakeFactory(HttpClient http) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => http;
}
