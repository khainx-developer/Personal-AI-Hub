using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace PersonalAIHub.Infrastructure.Health;

public static class DependencyHealthChecksExtensions
{
    public const string LiveTag = "live";
    public const string ReadyTag = "ready";
    public const string PostgresSetting = "ConnectionStrings:Postgres";

    public static IServiceCollection AddDependencyHealthChecks(
        this IServiceCollection services, IConfiguration configuration)
    {
        // Read lazily so settings added after this call (for example by a test host) are still seen.
        services.AddOptions<HealthOptions>()
            .Configure(o =>
            {
                var raw = configuration[HealthOptions.ProbeTimeoutSetting];
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    // An explicit hh:mm:ss form, so a bare "5" is rejected rather than read as seconds or days.
                    o.ProbeTimeout = TimeSpan.TryParseExact(raw, @"hh\:mm\:ss", System.Globalization.CultureInfo.InvariantCulture, out var t)
                        ? t
                        : TimeSpan.Zero;
                }
            })
            .Validate(o => o.ProbeTimeout > TimeSpan.Zero,
                $"{HealthOptions.ProbeTimeoutSetting} must be a time span greater than zero in the form hh:mm:ss, for example 00:00:05.")
            .ValidateOnStart();

        AddUrlOptions<QdrantOptions>(services, configuration, QdrantOptions.UrlSetting, (o, v) => o.Url = v, o => o.Url);
        AddUrlOptions<OllamaOptions>(services, configuration, OllamaOptions.UrlSetting, (o, v) => o.Url = v, o => o.Url);

        // One shared client; the handler recycles connections so DNS changes are picked up.
        services.AddSingleton(new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) }));

        services.AddHealthChecks();
        services.AddSingleton<IConfigureOptions<HealthCheckServiceOptions>>(sp =>
            new DependencyChecksRegistration(sp, configuration));
        return services;
    }

    private static void AddUrlOptions<T>(
        IServiceCollection services, IConfiguration configuration, string setting,
        Action<T, string?> set, Func<T, string?> get) where T : class
    {
        services.AddOptions<T>()
            .Configure(o => set(o, configuration[setting]))
            .Validate(o => IsValidOptionalHttpUrl(get(o)),
                $"{setting} must be an absolute http or https URL.")
            .ValidateOnStart();
    }

    private static bool IsValidOptionalHttpUrl(string? value) =>
        string.IsNullOrWhiteSpace(value)
        || (Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps));

    private sealed class DependencyChecksRegistration(IServiceProvider services, IConfiguration configuration)
        : IConfigureOptions<HealthCheckServiceOptions>
    {
        public void Configure(HealthCheckServiceOptions options)
        {
            var health = services.GetRequiredService<IOptions<HealthOptions>>();
            var http = services.GetRequiredService<HttpClient>();
            string[] tags = [ReadyTag];

            var postgres = configuration[PostgresSetting];
            if (!string.IsNullOrWhiteSpace(postgres))
            {
                options.Registrations.Add(new HealthCheckRegistration(
                    "postgres", _ => new PostgresHealthCheck(postgres, health), null, tags));
            }

            var qdrant = services.GetRequiredService<IOptions<QdrantOptions>>().Value.Url;
            if (!string.IsNullOrWhiteSpace(qdrant))
            {
                options.Registrations.Add(new HealthCheckRegistration(
                    "qdrant", _ => new QdrantHealthCheck(http, qdrant, health), null, tags));
            }

            var ollama = services.GetRequiredService<IOptions<OllamaOptions>>().Value.Url;
            if (!string.IsNullOrWhiteSpace(ollama))
            {
                options.Registrations.Add(new HealthCheckRegistration(
                    "ollama", _ => new OllamaHealthCheck(http, ollama, health), null, tags));
            }
        }
    }
}
