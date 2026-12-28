using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace PersonalAIHub.Api.Tests;

internal static class TestPorts
{
    public static int ClosedPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    public static string ClosedUrl() => $"http://127.0.0.1:{ClosedPort()}";

    public static string ClosedPostgres(string password = "unused") =>
        $"Host=127.0.0.1;Port={ClosedPort()};Username=u;Password={password};Database=d;Timeout=2";

    /// <summary>Starts a local server that answers 200 on the given paths.</summary>
    public static async Task<WebApplication> StartStubAsync(params string[] okPaths)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        foreach (var path in okPaths)
        {
            app.MapGet(path, () => Results.Ok());
        }

        await app.StartAsync();
        return app;
    }

    public static string UrlOf(WebApplication app) => app.Urls.First();
}
