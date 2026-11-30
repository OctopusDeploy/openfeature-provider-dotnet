using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Octopus.OpenFeature.Provider.SpecificationTests;

public sealed class Server : IAsyncLifetime
{
    static readonly string ContentHash = Convert.ToBase64String([0x01]);

    readonly ConcurrentDictionary<string, string> _responses = new();
    readonly WebApplication _app;

    public Server()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.SetMinimumLevel(LogLevel.Warning);

        _app = builder.Build();
        _app.Run(Respond);
    }

    public string Url => _app.Urls.Single();

    public ValueTask InitializeAsync() => new(_app.StartAsync());

    public string Configure(string json)
    {
        var token = Guid.NewGuid().ToString();
        _responses[token] = json;
        return token;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    async Task Respond(HttpContext context)
    {
        var request = context.Request;
        var response = context.Response;

        if (HttpMethods.IsGet(request.Method) && request.Path == "/api/feature-flags/check/v4/")
        {
            response.ContentType = "application/json";
            await response.WriteAsync($$"""{"contentHash":"{{ContentHash}}"}""", context.RequestAborted);
            return;
        }

        string? authorization = request.Headers.Authorization;
        if (HttpMethods.IsGet(request.Method)
            && request.Path == "/api/feature-flags/evaluations/v4/"
            && authorization is not null
            && authorization.StartsWith("Bearer ")
            && _responses.TryGetValue(authorization["Bearer ".Length..], out var responseBody))
        {
            response.ContentType = "application/json";
            response.Headers["ContentHash"] = ContentHash;
            await response.WriteAsync(responseBody, context.RequestAborted);
            return;
        }

        response.StatusCode = StatusCodes.Status401Unauthorized;
    }
}
