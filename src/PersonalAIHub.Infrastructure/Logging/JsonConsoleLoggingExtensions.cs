using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;

namespace PersonalAIHub.Infrastructure.Logging;

public static class JsonConsoleLoggingExtensions
{
    public static IServiceCollection AddJsonConsoleLogging(
        this IServiceCollection services, IConfiguration configuration)
    {
        // Read lazily so settings added after this call (for example by a test host) are still seen.
        services.AddOptions<LoggingFormatOptions>()
            .Configure(o => o.Enabled = bool.TryParse(configuration[$"{LoggingFormatOptions.SectionName}:Enabled"], out var on) && on)
            .ValidateOnStart();

        services.AddSingleton<IConfigureOptions<ConsoleLoggerOptions>, ConsoleFormatConfigurator>();
        services.Configure<JsonConsoleFormatterOptions>(o =>
        {
            o.IncludeScopes = true;
            o.UseUtcTimestamp = true;
            o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
        });
        return services;
    }

    private sealed class ConsoleFormatConfigurator(IOptions<LoggingFormatOptions> format)
        : IConfigureOptions<ConsoleLoggerOptions>
    {
        public void Configure(ConsoleLoggerOptions options) =>
            options.FormatterName = format.Value.Enabled
                ? ConsoleFormatterNames.Json
                : ConsoleFormatterNames.Simple;
    }
}
