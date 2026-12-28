using System.Net.Http.Json;

namespace PersonalAIHub.Api.Tests;

public sealed class LogSecretsTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_attempts_log_neither_the_password_nor_the_hash()
    {
        using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();

        using var ok = await client.PostAsJsonAsync("/api/auth/login",
            new { username = AuthTestFactory.Username, password = AuthTestFactory.Password }, Ct);
        using var bad = await client.PostAsJsonAsync("/api/auth/login",
            new { username = AuthTestFactory.Username, password = AuthTestFactory.Password + "x" }, Ct);

        Assert.Equal(System.Net.HttpStatusCode.NoContent, ok.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, bad.StatusCode);
        var entries = factory.Logs.Entries;
        Assert.NotEmpty(entries);
        foreach (var secret in new[] { AuthTestFactory.Password, factory.ConfiguredPasswordHash! })
        {
            Assert.DoesNotContain(entries, e =>
                e.Message.Contains(secret, StringComparison.Ordinal)
                || e.Template.Contains(secret, StringComparison.Ordinal)
                || e.Values.Values.Any(v => v?.ToString()?.Contains(secret, StringComparison.Ordinal) == true)
                || e.Scopes.Any(s => s?.ToString()?.Contains(secret, StringComparison.Ordinal) == true));
        }
    }

    [Fact]
    public async Task Login_logout_and_rate_limit_log_neither_the_token_nor_the_secrets()
    {
        using var factory = new AuthTestFactory { LoginPermitLimit = 3 };
        using var client = factory.CreateClient();
        const string wrongPassword = "unique-wrong-password-4821";

        using var ok = await client.PostAsJsonAsync("/api/auth/login",
            new { username = AuthTestFactory.Username, password = AuthTestFactory.Password }, Ct);
        var cookie = ok.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        var token = cookie["pah_session=".Length..];
        using var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logoutRequest.Headers.Add("Cookie", cookie);
        using var logout = await client.SendAsync(logoutRequest, Ct);
        using var bad = await client.PostAsJsonAsync("/api/auth/login",
            new { username = AuthTestFactory.Username, password = wrongPassword }, Ct);
        using var bad2 = await client.PostAsJsonAsync("/api/auth/login",
            new { username = AuthTestFactory.Username, password = wrongPassword }, Ct);
        using var limited = await client.PostAsJsonAsync("/api/auth/login",
            new { username = AuthTestFactory.Username, password = wrongPassword }, Ct);

        Assert.Equal(System.Net.HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.TooManyRequests, limited.StatusCode);
        var entries = factory.Logs.Entries;
        Assert.Contains(entries, e => e.Message.Contains("logout", StringComparison.OrdinalIgnoreCase));
        foreach (var secret in new[] { AuthTestFactory.Password, wrongPassword, factory.ConfiguredPasswordHash!, token })
        {
            Assert.DoesNotContain(entries, e =>
                e.Message.Contains(secret, StringComparison.Ordinal)
                || e.Template.Contains(secret, StringComparison.Ordinal)
                || e.Values.Values.Any(v => v?.ToString()?.Contains(secret, StringComparison.Ordinal) == true)
                || e.Scopes.Any(s => s?.ToString()?.Contains(secret, StringComparison.Ordinal) == true));
        }
    }
}
