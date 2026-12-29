using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Testcontainers.PostgreSql;

namespace PersonalAIHub.Api.Tests;

public sealed class HealthEndpointTests : IClassFixture<AuthTestFactory>
{
    private readonly AuthTestFactory _factory;

    public HealthEndpointTests(AuthTestFactory factory) => _factory = factory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static AuthTestFactory FactoryWith(params (string Key, string Value)[] settings) =>
        new() { ExtraConfig = settings.ToDictionary(s => s.Key, s => (string?)s.Value) };

    private static async Task<(HttpStatusCode Status, JsonElement Body)> GetReadyAsync(AuthTestFactory factory)
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health/ready", Ct);
        var json = await response.Content.ReadAsStringAsync(Ct);
        return (response.StatusCode, JsonDocument.Parse(json).RootElement.Clone());
    }

    private static string StatusOf(JsonElement body, string name) =>
        body.GetProperty("checks").EnumerateArray()
            .Single(c => c.GetProperty("name").GetString() == name)
            .GetProperty("status").GetString()!;

    [Fact]
    public async Task Live_returns_200_healthy()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/health/live", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Live_ignores_a_dead_database()
    {
        using var factory = FactoryWith((DependencyKeys.Postgres, TestPorts.ClosedPostgres()));
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/live", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Ready_with_nothing_configured_is_healthy_with_no_checks()
    {
        var (status, body) = await GetReadyAsync(_factory);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Healthy", body.GetProperty("status").GetString());
        Assert.Equal(0, body.GetProperty("checks").GetArrayLength());
    }

    [Fact]
    public async Task Ready_reports_unhealthy_postgres()
    {
        using var factory = FactoryWith((DependencyKeys.Postgres, TestPorts.ClosedPostgres()));

        var (status, body) = await GetReadyAsync(factory);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, status);
        Assert.Equal("Unhealthy", StatusOf(body, "postgres"));
    }

    [Fact]
    public async Task Ready_reports_healthy_postgres()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
        await postgres.StartAsync(Ct);
        using var factory = FactoryWith((DependencyKeys.Postgres, postgres.GetConnectionString()));

        var (status, body) = await GetReadyAsync(factory);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Healthy", StatusOf(body, "postgres"));
    }

    [Theory]
    [InlineData("Qdrant:Url", "qdrant")]
    [InlineData("Ollama:Url", "ollama")]
    public async Task Ready_reports_unhealthy_http_dependency(string setting, string name)
    {
        using var factory = FactoryWith((setting, TestPorts.ClosedUrl()));

        var (status, body) = await GetReadyAsync(factory);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, status);
        Assert.Equal("Unhealthy", StatusOf(body, name));
    }

    [Fact]
    public async Task Ready_reports_healthy_dependencies()
    {
        await using var qdrant = await TestPorts.StartStubAsync("/readyz");
        await using var ollama = await TestPorts.StartStubAsync("/api/version");
        using var factory = FactoryWith(
            ("Qdrant:Url", TestPorts.UrlOf(qdrant)), ("Ollama:Url", TestPorts.UrlOf(ollama)));

        var (status, body) = await GetReadyAsync(factory);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Healthy", StatusOf(body, "qdrant"));
        Assert.Equal("Healthy", StatusOf(body, "ollama"));
    }

    [Fact]
    public async Task Ready_times_out_on_a_dependency_that_never_responds()
    {
        var hung = new TcpListener(IPAddress.Loopback, 0);
        hung.Start();
        try
        {
            var port = ((IPEndPoint)hung.LocalEndpoint).Port;
            using var factory = FactoryWith(("Qdrant:Url", $"http://127.0.0.1:{port}"));
            // Build the host first so only the readiness request is timed.
            using var client = factory.CreateClient();
            var clock = Stopwatch.StartNew();

            using var response = await client.GetAsync("/health/ready", Ct);
            var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement.Clone();

            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(6), $"took {clock.Elapsed}");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Equal("Unhealthy", StatusOf(body, "qdrant"));
        }
        finally
        {
            hung.Stop();
        }
    }

    [Theory]
    [InlineData("Qdrant:Url", "not a url")]
    [InlineData("Qdrant:Url", "ftp://x")]
    [InlineData("Qdrant:Url", "/relative")]
    [InlineData("Ollama:Url", "not a url")]
    [InlineData("Ollama:Url", "ftp://x")]
    [InlineData("Ollama:Url", "/relative")]
    public void Invalid_dependency_url_fails_host_start_naming_the_setting(string setting, string value)
    {
        using var factory = FactoryWith((setting, value));

        var ex = Assert.Throws<Microsoft.Extensions.Options.OptionsValidationException>(() => factory.CreateClient());

        Assert.Contains(setting, ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/any-other-path")]
    public async Task Other_paths_return_404(string path)
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(path, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

internal static class DependencyKeys
{
    public const string Postgres = "ConnectionStrings:Postgres";
}
