using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PersonalAIHub.Application.Ai;
using PersonalAIHub.Infrastructure.Health;

namespace PersonalAIHub.Infrastructure.Ai;

public static class AiServiceCollectionExtensions
{
    public static IServiceCollection AddAiGateway(this IServiceCollection services, IConfiguration configuration)
    {
        // Read lazily so settings added after this call (for example by a test host) are still seen.
        services.AddOptions<OllamaOptions>()
            .Configure(o => o.Url = configuration[OllamaOptions.UrlSetting]);

        services.AddOptions<OllamaChatOptions>()
            .Configure(o =>
            {
                o.MaxPromptChars = ReadInt(configuration, OllamaChatOptions.MaxPromptCharsSetting, o.MaxPromptChars);
                o.MaxOutputChars = ReadInt(configuration, OllamaChatOptions.MaxOutputCharsSetting, o.MaxOutputChars);
                var raw = configuration[OllamaChatOptions.RequestTimeoutSetting];
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    o.RequestTimeout = TimeSpan.TryParseExact(raw, @"hh\:mm\:ss", CultureInfo.InvariantCulture, out var t)
                        ? t
                        : TimeSpan.Zero;
                }
            })
            .Validate(o => o.MaxPromptChars > 0, $"{OllamaChatOptions.MaxPromptCharsSetting} must be greater than zero.")
            .Validate(o => o.MaxOutputChars > 0, $"{OllamaChatOptions.MaxOutputCharsSetting} must be greater than zero.")
            .Validate(o => o.RequestTimeout > TimeSpan.Zero,
                $"{OllamaChatOptions.RequestTimeoutSetting} must be a time span greater than zero in the form hh:mm:ss, for example 00:02:00.")
            .ValidateOnStart();

        // The per-call timeout lives in the adapter, so the client itself never times out.
        services.AddHttpClient(OllamaChatProvider.HttpClientName, client =>
            {
                client.Timeout = Timeout.InfiniteTimeSpan;
                client.MaxResponseContentBufferSize = OllamaChatProvider.MaxResponseBytes;
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            });

        services.AddSingleton<IChatProvider, OllamaChatProvider>();
        services.AddSingleton<IChatLimits, OllamaChatLimits>();
        services.AddScoped<AiGateway>();
        return services;
    }

    // A missing value keeps the default; an unparsable one becomes 0 so validation rejects it at start-up.
    private static int ReadInt(IConfiguration configuration, string key, int fallback)
    {
        var raw = configuration[key];
        if (string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        return int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : 0;
    }
}
