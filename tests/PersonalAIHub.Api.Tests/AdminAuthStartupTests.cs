using Microsoft.Extensions.Options;

namespace PersonalAIHub.Api.Tests;

public sealed class AdminAuthStartupTests
{
    private static Exception StartHost(AuthTestFactory factory)
    {
        using (factory)
        {
            return Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        }
    }

    [Fact]
    public void Missing_username_fails_startup_and_names_the_setting()
    {
        var error = StartHost(new AuthTestFactory { ConfiguredUsername = null });

        Assert.Contains("ADMIN_USERNAME", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_password_hash_fails_startup_and_names_the_setting()
    {
        var error = StartHost(new AuthTestFactory { ConfiguredPasswordHash = null });

        Assert.Contains("ADMIN_PASSWORD_HASH", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Zero_login_permit_limit_fails_startup_and_names_the_setting()
    {
        var error = StartHost(new AuthTestFactory { LoginPermitLimit = 0 });

        Assert.Contains("AdminLoginRateLimit:PermitLimit", error.ToString(), StringComparison.Ordinal);
        Assert.Contains(nameof(OptionsValidationException), error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Zero_login_window_fails_startup_and_names_the_setting()
    {
        var error = StartHost(new AuthTestFactory { LoginWindow = TimeSpan.Zero });

        Assert.Contains("AdminLoginRateLimit:Window", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Invalid_hash_format_fails_startup()
    {
        var error = StartHost(new AuthTestFactory { ConfiguredPasswordHash = "plain-text" });

        Assert.Contains("ADMIN_PASSWORD_HASH", error.ToString(), StringComparison.Ordinal);
        Assert.Contains(nameof(OptionsValidationException), error.ToString(), StringComparison.Ordinal);
    }
}
