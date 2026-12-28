using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PersonalAIHub.Api.Auth;

namespace PersonalAIHub.Api.Tests;

public sealed class AuthTestFactory : WebApplicationFactory<Program>
{
    public const string Username = "test-admin";
    public const string Password = "test-only-password";

    // Hashing at the minimum iteration count is slow, so compute it once.
    private static readonly string Hash = PasswordHasher.Hash(Password);

    public CapturingLoggerProvider Logs { get; } = new();

    public string? ConfiguredUsername { get; init; } = Username;

    public string? ConfiguredPasswordHash { get; init; } = Hash;

    // Generous by default so the shared fixture never trips the limiter; rate-limit tests lower it.
    public int LoginPermitLimit { get; init; } = 1000;

    public TimeSpan LoginWindow { get; init; } = TimeSpan.FromHours(1);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Empty values override any ADMIN_* variables set on the machine running the tests.
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ADMIN_USERNAME"] = ConfiguredUsername ?? string.Empty,
            ["ADMIN_PASSWORD_HASH"] = ConfiguredPasswordHash ?? string.Empty,
            ["AdminLoginRateLimit:PermitLimit"] = LoginPermitLimit.ToString(CultureInfo.InvariantCulture),
            ["AdminLoginRateLimit:Window"] = LoginWindow.ToString("c", CultureInfo.InvariantCulture),
        }));
        builder.ConfigureServices(s => s.AddSingleton<ILoggerProvider>(Logs));
    }
}

public sealed class CapturingLoggerProvider : ILoggerProvider
{
    private readonly List<string> _messages = [];

    public IReadOnlyList<string> Messages
    {
        get { lock (_messages) { return [.. _messages]; } }
    }

    public ILogger CreateLogger(string categoryName) => new CapturingLogger(this);

    public void Dispose()
    {
    }

    private sealed class CapturingLogger(CapturingLoggerProvider owner) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            lock (owner._messages)
            {
                owner._messages.Add(formatter(state, exception));
            }
        }
    }
}
