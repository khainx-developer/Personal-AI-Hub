using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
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

    public IReadOnlyDictionary<string, string?> ExtraConfig { get; init; } = new Dictionary<string, string?>();

    public TimeProvider? TimeProviderOverride { get; init; }

    // Adds a test-only protected route; production maps none yet.
    public bool MapTestProtectedRoute { get; init; }

    public TimeSpan LoginWindow { get; init; } = TimeSpan.FromHours(1);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Empty values override any ADMIN_* or dependency variables set on the machine running the tests.
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ADMIN_USERNAME"] = ConfiguredUsername ?? string.Empty,
                ["ADMIN_PASSWORD_HASH"] = ConfiguredPasswordHash ?? string.Empty,
                ["AdminLoginRateLimit:PermitLimit"] = LoginPermitLimit.ToString(CultureInfo.InvariantCulture),
                ["AdminLoginRateLimit:Window"] = LoginWindow.ToString("c", CultureInfo.InvariantCulture),
                ["ConnectionStrings:Postgres"] = string.Empty,
                ["Qdrant:Url"] = string.Empty,
                ["Ollama:Url"] = string.Empty,
            });
            config.AddInMemoryCollection(ExtraConfig);
        });
        builder.ConfigureServices(s =>
        {
            s.AddSingleton<ILoggerProvider>(Logs);
            if (TimeProviderOverride is not null)
            {
                s.AddSingleton(TimeProviderOverride);
            }

            if (MapTestProtectedRoute)
            {
                s.AddSingleton<IStartupFilter>(new TestProtectedRouteStartupFilter());
            }
        });
    }
}

// Runs the same UseAdminAuth as production on a test-only branch, so the route does not ship.
internal sealed class TestProtectedRouteStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Map("/test", branch =>
        {
            branch.UseRouting();
            branch.UseAdminAuth();
            branch.UseEndpoints(endpoints =>
                endpoints.MapGet("/protected", () => Results.Ok(new { secret = "protected-payload" }))
                    .RequireAuthorization());
        });
        next(app);
    };
}

public sealed record CapturedLog(
    LogLevel Level, string Category, string Message, string Template,
    IReadOnlyDictionary<string, object?> Values, IReadOnlyList<object?> Scopes);

public sealed class CapturingLoggerProvider : ILoggerProvider, ISupportExternalScope
{
    private readonly List<CapturedLog> _entries = [];
    private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();

    public IReadOnlyList<CapturedLog> Entries
    {
        get { lock (_entries) { return [.. _entries]; } }
    }

    public IReadOnlyList<string> Messages => [.. Entries.Select(e => e.Message)];

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;

    public ILogger CreateLogger(string categoryName) => new CapturingLogger(this, categoryName);

    public void Dispose()
    {
    }

    private sealed class CapturingLogger(CapturingLoggerProvider owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull =>
            owner._scopes.Push(state);

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var values = (state as IEnumerable<KeyValuePair<string, object?>>)?
                .ToDictionary(kv => kv.Key, kv => kv.Value) ?? [];
            var template = values.GetValueOrDefault("{OriginalFormat}") as string ?? string.Empty;
            var scopes = new List<object?>();
            owner._scopes.ForEachScope((scope, list) => list.Add(scope), scopes);
            var entry = new CapturedLog(logLevel, category, formatter(state, exception), template, values, scopes);
            lock (owner._entries)
            {
                owner._entries.Add(entry);
            }
        }
    }
}
