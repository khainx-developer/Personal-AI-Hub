using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using PersonalAIHub.Infrastructure.Logging;

namespace PersonalAIHub.Infrastructure.Tests;

// Console.SetOut is process-wide, so these tests must not run in parallel with each other.
[Collection("console")]
public sealed class JsonLoggingTests
{
    private static ServiceCollection Services(string? enabled)
    {
        var values = new Dictionary<string, string?>();
        if (enabled is not null)
        {
            values["Logging:Json:Enabled"] = enabled;
        }

        var config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddJsonConsoleLogging(config);
        return services;
    }

    [Theory]
    [InlineData(null, "simple")]
    [InlineData("false", "simple")]
    [InlineData("true", "json")]
    public void Format_is_selected_by_the_setting(string? enabled, string expected)
    {
        using var sp = Services(enabled).BuildServiceProvider();

        Assert.Equal(expected, sp.GetRequiredService<IOptions<ConsoleLoggerOptions>>().Value.FormatterName);
    }

    [Fact]
    public void Json_lines_have_the_expected_shape()
    {
        var original = Console.Out;
        var writer = new StringWriter();
        Console.SetOut(writer);
        try
        {
            var services = Services("true");
            services.AddLogging(b => b.AddConsole());
            using (var sp = services.BuildServiceProvider())
            {
                var logger = sp.GetRequiredService<ILogger<JsonLoggingTests>>();
                using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = "abc-1" }))
                {
                    logger.LogInformation("Processed {Count} items for {Name}", 3, "alpha");
                }
            }
        }
        finally
        {
            Console.SetOut(original);
        }

        var lines = writer.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var line = Assert.Single(lines);
        var root = JsonDocument.Parse(line).RootElement;
        Assert.Equal(JsonValueKind.Object, root.ValueKind);
        foreach (var key in new[] { "Timestamp", "LogLevel", "Category", "Message" })
        {
            Assert.True(root.TryGetProperty(key, out _), $"missing {key}");
        }

        Assert.Equal("Processed 3 items for alpha", root.GetProperty("Message").GetString());
        var state = root.GetProperty("State");
        Assert.Equal(3, state.GetProperty("Count").GetInt32());
        Assert.Equal("alpha", state.GetProperty("Name").GetString());
        Assert.Contains("abc-1", root.GetProperty("Scopes").GetRawText(), StringComparison.Ordinal);
    }
}
