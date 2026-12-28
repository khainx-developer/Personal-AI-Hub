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
}
