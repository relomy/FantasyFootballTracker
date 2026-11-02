// In FantasyFootball.Api
using FantasyFootball.Application.Abstractions;

namespace FantasyFootball.Api.Composition;

public sealed class WebHostDataPathProvider : IAppDataPathProvider
{
    private readonly IWebHostEnvironment _env;

    public WebHostDataPathProvider(IWebHostEnvironment env)
    {
        _env = env;
    }

    public string GetDataDirectory()
    {
        var path = Path.Combine(_env.ContentRootPath, "data");
        Directory.CreateDirectory(path);
        return path;
    }
}
