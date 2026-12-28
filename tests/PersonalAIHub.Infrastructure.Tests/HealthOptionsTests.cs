using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PersonalAIHub.Infrastructure.Health;

namespace PersonalAIHub.Infrastructure.Tests;

public sealed class HealthOptionsTests
{
    private static ServiceProvider Build(params (string Key, string Value)[] settings)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value))
            .Build();
        var services = new ServiceCollection();
        services.AddDependencyHealthChecks(config);
        return services.BuildServiceProvider();
    }

    [Theory]
    [InlineData("not a url")]
    [InlineData("ftp://x")]
    [InlineData("/relative")]
    public void Invalid_urls_are_rejected_naming_the_setting(string value)
    {
        using var sp = Build(("Qdrant:Url", value), ("Ollama:Url", value));

        var qdrant = Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<QdrantOptions>>().Value);
        var ollama = Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<OllamaOptions>>().Value);

        Assert.Contains("Qdrant:Url", qdrant.Message, StringComparison.Ordinal);
        Assert.Contains("Ollama:Url", ollama.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("http://qdrant:6333")]
    [InlineData("https://example.test")]
    public void Absolute_http_urls_are_accepted(string value)
    {
        using var sp = Build(("Qdrant:Url", value), ("Ollama:Url", value));

        Assert.Equal(value, sp.GetRequiredService<IOptions<QdrantOptions>>().Value.Url);
        Assert.Equal(value, sp.GetRequiredService<IOptions<OllamaOptions>>().Value.Url);
    }

    [Fact]
    public void Missing_urls_are_accepted()
    {
        using var sp = Build();

        Assert.Null(sp.GetRequiredService<IOptions<QdrantOptions>>().Value.Url);
        Assert.Null(sp.GetRequiredService<IOptions<OllamaOptions>>().Value.Url);
        Assert.Equal(TimeSpan.FromSeconds(5), sp.GetRequiredService<IOptions<HealthOptions>>().Value.ProbeTimeout);
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:00:01")]
    [InlineData("garbage")]
    [InlineData("5")]
    public void Non_positive_timeout_is_rejected_naming_the_setting(string value)
    {
        using var sp = Build(("Health:ProbeTimeout", value));

        var ex = Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<HealthOptions>>().Value);

        Assert.Contains("Health:ProbeTimeout", ex.Message, StringComparison.Ordinal);
    }
}
