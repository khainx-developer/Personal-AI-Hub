using System.Net;
using System.Net.Http.Json;

namespace PersonalAIHub.Api.Tests;

public sealed class AuthLogoutTests : IClassFixture<AuthTestFactory>
{
    private readonly AuthTestFactory _factory;

    public AuthLogoutTests(AuthTestFactory factory) => _factory = factory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<string> SignInAsync(HttpClient client)
    {
        using var login = await client.PostAsJsonAsync("/api/auth/login",
            new { username = AuthTestFactory.Username, password = AuthTestFactory.Password }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        return login.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
    }

    private static async Task<HttpResponseMessage> SendWithCookieAsync(HttpClient client, HttpMethod method, string path, string? cookie)
    {
        using var request = new HttpRequestMessage(method, path);
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        return await client.SendAsync(request, Ct);
    }

    [Fact]
    public async Task Logout_returns_204_clears_the_cookie_and_ends_the_session()
    {
        using var client = _factory.CreateClient();
        var cookie = await SignInAsync(client);

        using var logout = await SendWithCookieAsync(client, HttpMethod.Post, "/api/auth/logout", cookie);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        var cleared = Assert.Single(logout.Headers.GetValues("Set-Cookie"), c => c.StartsWith("pah_session=;", StringComparison.Ordinal));
        Assert.Contains("expires=", cleared, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cleared, StringComparison.OrdinalIgnoreCase);
        using var session = await SendWithCookieAsync(client, HttpMethod.Get, "/api/auth/session", cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, session.StatusCode);
    }

    [Fact]
    public async Task Logout_without_a_session_returns_204()
    {
        using var client = _factory.CreateClient();

        using var none = await SendWithCookieAsync(client, HttpMethod.Post, "/api/auth/logout", null);
        using var unknown = await SendWithCookieAsync(client, HttpMethod.Post, "/api/auth/logout", "pah_session=unknown-token");

        Assert.Equal(HttpStatusCode.NoContent, none.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, unknown.StatusCode);
    }

    [Fact]
    public async Task Logout_twice_with_the_same_token_returns_204_both_times()
    {
        using var client = _factory.CreateClient();
        var cookie = await SignInAsync(client);

        using var first = await SendWithCookieAsync(client, HttpMethod.Post, "/api/auth/logout", cookie);
        using var second = await SendWithCookieAsync(client, HttpMethod.Post, "/api/auth/logout", cookie);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
    }
}
