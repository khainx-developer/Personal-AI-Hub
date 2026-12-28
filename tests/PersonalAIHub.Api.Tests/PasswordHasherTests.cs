using PersonalAIHub.Api.Auth;

namespace PersonalAIHub.Api.Tests;

public sealed class PasswordHasherTests
{
    [Fact]
    public void Hash_then_verify_returns_true()
    {
        var hash = PasswordHasher.Hash("test-only-password");

        Assert.True(PasswordHasher.Verify("test-only-password", hash));
    }

    [Fact]
    public void Wrong_password_returns_false()
    {
        var hash = PasswordHasher.Hash("test-only-password");

        Assert.False(PasswordHasher.Verify("another-password", hash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("plain-text")]
    [InlineData("pbkdf2-sha256$600000$not-base64!$also-not")]
    [InlineData("pbkdf2-sha256$abc$AAAA$AAAA")]
    [InlineData("pbkdf2-sha256$1000$AAAA$AAAA")]
    public void Malformed_hash_returns_false_without_throwing(string stored)
    {
        Assert.False(PasswordHasher.Verify("x", stored));
        Assert.False(PasswordHasher.IsValidFormat(stored));
    }

    [Fact]
    public void Too_few_iterations_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PasswordHasher.Hash("x", PasswordHasher.MinIterations - 1));
    }
}
