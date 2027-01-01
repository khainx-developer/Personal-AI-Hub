using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PersonalAIHub.Infrastructure.Ai;

namespace PersonalAIHub.Infrastructure.Tests.Ai;

public sealed class OllamaChatOptionsTests
{
    private static OllamaChatOptions Resolve(params (string Key, string Value)[] settings)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value))
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAiGateway(config);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<OllamaChatOptions>>().Value;
    }

    [Fact]
    public void Defaults_are_8000_4000_and_120_seconds()
    {
        var options = Resolve();

        Assert.Equal(8000, options.MaxPromptChars);
        Assert.Equal(4000, options.MaxOutputChars);
        Assert.Equal(TimeSpan.FromSeconds(120), options.RequestTimeout);
    }

    [Fact]
    public void Configured_values_are_read()
    {
        var options = Resolve(
            (OllamaChatOptions.MaxPromptCharsSetting, "10"),
            (OllamaChatOptions.MaxOutputCharsSetting, "20"),
            (OllamaChatOptions.RequestTimeoutSetting, "00:00:05"));

        Assert.Equal(10, options.MaxPromptChars);
        Assert.Equal(20, options.MaxOutputChars);
        Assert.Equal(TimeSpan.FromSeconds(5), options.RequestTimeout);
    }

    [Theory]
    [InlineData(OllamaChatOptions.MaxPromptCharsSetting, "0")]
    [InlineData(OllamaChatOptions.MaxPromptCharsSetting, "-1")]
    [InlineData(OllamaChatOptions.MaxPromptCharsSetting, "abc")]
    [InlineData(OllamaChatOptions.MaxOutputCharsSetting, "0")]
    [InlineData(OllamaChatOptions.MaxOutputCharsSetting, "-5")]
    [InlineData(OllamaChatOptions.RequestTimeoutSetting, "00:00:00")]
    [InlineData(OllamaChatOptions.RequestTimeoutSetting, "5")]
    public void Non_positive_or_unparsable_values_fail_validation(string key, string value)
    {
        Assert.Throws<OptionsValidationException>(() => Resolve((key, value)));
    }
}
