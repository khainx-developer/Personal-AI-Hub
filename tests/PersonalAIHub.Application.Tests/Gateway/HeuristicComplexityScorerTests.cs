using Microsoft.Extensions.Options;
using PersonalAIHub.Application.Gateway;
using PersonalAIHub.Domain.Gateway;

namespace PersonalAIHub.Application.Tests.Gateway;

public class HeuristicComplexityScorerTests
{
    private static Classification Classify(AiRequestContext c, ComplexityScorerOptions? o = null)
    {
        var options = Options.Create(o ?? new ComplexityScorerOptions());
        return new TaskClassifier(new HeuristicComplexityScorer(options), options).Classify(c);
    }

    [Fact]
    public void Missing_inputs_contribute_zero_and_tier_is_low()
    {
        var result = Classify(new AiRequestContext(AiTaskType.Chat));
        Assert.Equal(0.0, result.Score);
        Assert.Equal(ComplexityTier.Low, result.Tier);
    }

    [Fact]
    public void Mid_input_is_medium()
    {
        // tokens 0.25 + sources 0.20 (ceiling hit) = 0.45
        var result = Classify(new AiRequestContext(AiTaskType.Chat, EstimatedTokens: 8000, SourceCount: 5));
        Assert.Equal(0.45, result.Score, 6);
        Assert.Equal(ComplexityTier.Medium, result.Tier);
    }

    [Fact]
    public void Heavy_input_is_high_and_score_never_exceeds_one()
    {
        var result = Classify(new AiRequestContext(
            AiTaskType.ComplexReasoning, 100_000, 50, OutputKind.OpenReasoning,
            ComplexityFlags.DoubleCheck, 0.0, 1.0));
        Assert.Equal(1.0, result.Score, 6);
        Assert.Equal(ComplexityTier.High, result.Tier);
    }

    [Theory]
    [InlineData(0.29, ComplexityTier.Low)]
    [InlineData(0.30, ComplexityTier.Medium)]
    [InlineData(0.65, ComplexityTier.Medium)]
    [InlineData(0.66, ComplexityTier.High)]
    public void Tier_boundaries(double score, ComplexityTier expected)
    {
        var options = Options.Create(new ComplexityScorerOptions());
        var classifier = new TaskClassifier(new FixedScorer(score), options);
        Assert.Equal(expected, classifier.Classify(new AiRequestContext(AiTaskType.Chat)).Tier);
    }

    [Fact]
    public void Same_input_gives_same_score()
    {
        var c = new AiRequestContext(AiTaskType.Chat, 1234, 2, OutputKind.Structured, ComplexityFlags.None, 0.4, 0.1);
        Assert.Equal(Classify(c).Score, Classify(c).Score);
    }

    [Fact]
    public void Low_retrieval_confidence_raises_score()
    {
        var low = Classify(new AiRequestContext(AiTaskType.Chat, RetrievalConfidence: 0.1)).Score;
        var high = Classify(new AiRequestContext(AiTaskType.Chat, RetrievalConfidence: 0.9)).Score;
        Assert.True(low > high);
    }

    [Theory]
    [InlineData(0.65, 0.30)]
    [InlineData(0.30, 0.30)]
    [InlineData(0.0, 0.5)]
    [InlineData(0.3, 1.0)]
    [InlineData(-0.1, 0.5)]
    public void Options_validation_rejects_bad_thresholds(double low, double high)
    {
        var result = new ComplexityScorerOptionsValidator().Validate(null,
            new ComplexityScorerOptions { LowThreshold = low, HighThreshold = high });
        Assert.True(result.Failed);
    }

    [Fact]
    public void Default_options_are_valid() =>
        Assert.True(new ComplexityScorerOptionsValidator().Validate(null, new ComplexityScorerOptions()).Succeeded);

    private sealed class FixedScorer(double score) : IComplexityScorer
    {
        public double Score(AiRequestContext context) => score;
    }
}
