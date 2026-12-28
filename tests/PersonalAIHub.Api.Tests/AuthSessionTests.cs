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
