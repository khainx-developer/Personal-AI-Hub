using System.Net;
using System.Net.Http.Json;

namespace PersonalAIHub.Api.Tests;

public sealed class AuthRateLimitTests
{
    private const int Limit = 5;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static AuthTestFactory LimitedFactory() =>
        new() { LoginPermitLimit = Limit, LoginWindow = TimeSpan.FromHours(1) };

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { username = AuthTestFactory.Username, password }, Ct);

    [Fact]
    public async Task Attempt_after_the_limit_in_the_window_returns_429_with_a_generic_problem_body()
    {
        using var factory = LimitedFactory();
        using var client = factory.CreateClient();
        for (var i = 0; i < Limit; i++)
        {
            using var attempt = await LoginAsync(client, "wrong-password");
            Assert.Equal(HttpStatusCode.Unauthorized, attempt.StatusCode);
        }

        using var limited = await LoginAsync(client, "wrong-password");

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.RetryAfter is not null);
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);
        var body = await limited.Content.ReadAsStringAsync(Ct);
        Assert.Contains("Too many sign-in attempts", body, StringComparison.Ordinal);
        Assert.DoesNotContain("wrong-password", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Correct_password_is_also_rejected_while_the_limit_is_active()
    {
        using var factory = LimitedFactory();
        using var client = factory.CreateClient();
        for (var i = 0; i < Limit; i++)
        {
            using var attempt = await LoginAsync(client, "wrong-password");
        }

        using var response = await LoginAsync(client, AuthTestFactory.Password);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Rate_limit_rejections_are_logged_without_the_password()
    {
        using var factory = LimitedFactory();
        using var client = factory.CreateClient();
        for (var i = 0; i < Limit; i++)
        {
            using var attempt = await LoginAsync(client, "wrong-password");
        }
        using var limited = await LoginAsync(client, AuthTestFactory.Password);

        Assert.Contains(factory.Logs.Messages, m => m.Contains("rate limit", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(factory.Logs.Messages, m => m.Contains(AuthTestFactory.Password, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Limit_does_not_apply_to_other_routes()
    {
        using var factory = LimitedFactory();
        using var client = factory.CreateClient();
        for (var i = 0; i < Limit + 1; i++)
        {
            using var attempt = await LoginAsync(client, "wrong-password");
        }

        using var health = await client.GetAsync("/health/live", Ct);

        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }
}
