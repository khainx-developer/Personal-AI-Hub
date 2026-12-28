using System.Net;
using System.Net.Http.Json;

namespace PersonalAIHub.Api.Tests;

public sealed class AuthSessionTests : IClassFixture<AuthTestFactory>
{
    private readonly AuthTestFactory _factory;

    public AuthSessionTests(AuthTestFactory factory) => _factory = factory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Session_without_cookie_returns_401()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/api/auth/session", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("no-store", response.Headers.GetValues("Cache-Control"));
    }

    [Fact]
    public async Task Session_with_cookie_from_successful_login_returns_204()
    {
        using var client = _factory.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/auth/login",
            new { username = AuthTestFactory.Username, password = AuthTestFactory.Password }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);

        using var response = await client.GetAsync("/api/auth/session", Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains("no-store", response.Headers.GetValues("Cache-Control"));
    }

    private static async Task<(AuthTestFactory Factory, HttpClient Client, ManualTimeProvider Time)> SignedInAsync()
    {
        var time = new ManualTimeProvider();
        var factory = new AuthTestFactory { TimeProviderOverride = time };
        var client = factory.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/auth/login",
            new { username = AuthTestFactory.Username, password = AuthTestFactory.Password }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        return (factory, client, time);
    }

    [Fact]
    public async Task Session_is_rejected_after_eight_hours_without_a_request()
    {
        var (factory, client, time) = await SignedInAsync();
        using var _ = factory;
        using var __ = client;
        time.Advance(TimeSpan.FromHours(8) + TimeSpan.FromSeconds(1));

        using var response = await client.GetAsync("/api/auth/session", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Each_request_inside_the_window_renews_the_expiry()
    {
        var (factory, client, time) = await SignedInAsync();
        using var _ = factory;
        using var __ = client;

        time.Advance(TimeSpan.FromHours(7));
        using var first = await client.GetAsync("/api/auth/session", Ct);
        time.Advance(TimeSpan.FromHours(7));
        using var second = await client.GetAsync("/api/auth/session", Ct);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
    }

    [Fact]
    public async Task Forged_cookie_returns_401()
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
        request.Headers.Add("Cookie", "pah_session=forged-token-value");

        using var response = await client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Cookie_from_another_server_instance_returns_401()
    {
        using var otherServer = new AuthTestFactory();
        using var otherClient = otherServer.CreateClient();
        using var login = await otherClient.PostAsJsonAsync("/api/auth/login",
            new { username = AuthTestFactory.Username, password = AuthTestFactory.Password }, Ct);
        var cookie = login.Headers.GetValues("Set-Cookie").Single().Split(';')[0];

        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
        request.Headers.Add("Cookie", cookie);
        using var response = await client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
