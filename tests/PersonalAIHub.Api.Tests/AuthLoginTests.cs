using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PersonalAIHub.Api.Tests;

public sealed class AuthLoginTests : IClassFixture<AuthTestFactory>
{
    private readonly AuthTestFactory _factory;

    public AuthLoginTests(AuthTestFactory factory) => _factory = factory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<HttpResponseMessage> LoginAsync(string username, string password, HttpClient? client = null) =>
        (client ?? _factory.CreateClient()).PostAsJsonAsync("/api/auth/login", new { username, password }, Ct);

    [Fact]
    public async Task Correct_credentials_return_204_and_a_session_cookie()
    {
        using var response = await LoginAsync(AuthTestFactory.Username, AuthTestFactory.Password);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("pah_session=", StringComparison.Ordinal));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secure", cookie, StringComparison.OrdinalIgnoreCase);
        var token = cookie["pah_session=".Length..].Split(';')[0];
        Assert.True(token.Length >= 43);
        Assert.Matches("^[A-Za-z0-9_-]+$", token);
    }

    [Fact]
    public async Task Wrong_password_returns_401_without_cookie()
    {
        using var response = await LoginAsync(AuthTestFactory.Username, "wrong-password");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("wrong-password", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Wrong_username_returns_401_without_cookie()
    {
        using var response = await LoginAsync("someone-else", AuthTestFactory.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("not json")]
    public async Task Empty_or_malformed_body_returns_401_without_cookie(string body)
    {
        using var client = _factory.CreateClient();
        using var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");

        using var response = await client.PostAsync("/api/auth/login", content, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Successful_login_does_not_leak_the_password_into_the_body_or_logs()
    {
        using var response = await LoginAsync(AuthTestFactory.Username, AuthTestFactory.Password);

        Assert.DoesNotContain(AuthTestFactory.Password, await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.DoesNotContain(_factory.Logs.Messages, m => m.Contains(AuthTestFactory.Password, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Https_request_gets_a_secure_cookie()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        using var response = await LoginAsync(AuthTestFactory.Username, AuthTestFactory.Password, client);

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
    }
}
