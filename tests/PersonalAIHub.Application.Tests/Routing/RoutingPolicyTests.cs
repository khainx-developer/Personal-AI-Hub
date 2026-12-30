using PersonalAIHub.Application.Routing;
using PersonalAIHub.Domain.Routing;

namespace PersonalAIHub.Application.Tests.Routing;

public sealed class RoutingPolicyTests
{
    private readonly RoutingPolicy _policy = new();

    [Theory]
    [InlineData(AiTaskType.Chat, DataClassification.Sensitive, true, false)]
    [InlineData(AiTaskType.Chat, DataClassification.Sensitive, false, false)]
    [InlineData(AiTaskType.SensitiveDocumentAnalysis, DataClassification.Private, true, false)]
    [InlineData(AiTaskType.SensitiveDocumentAnalysis, null, true, false)]
    [InlineData(AiTaskType.Chat, DataClassification.Private, false, false)]
    [InlineData(AiTaskType.Chat, DataClassification.Private, true, true)]
    [InlineData(AiTaskType.Chat, null, true, true)]
    [InlineData(AiTaskType.Chat, null, false, false)]
    public void Cloud_decision_matrix(AiTaskType type, DataClassification? classification, bool ruleAllows, bool expected)
    {
        var decision = _policy.Evaluate(type, classification, ruleAllows);

        Assert.Equal(expected, decision.CloudAllowed);
        Assert.False(string.IsNullOrWhiteSpace(decision.Reason));
    }

    [Fact]
    public void Missing_classification_is_treated_as_private()
    {
        var decision = _policy.Evaluate(AiTaskType.Chat, null, true);

        Assert.Equal(DataClassification.Private, decision.EffectiveClassification);
        Assert.Equal(_policy.Evaluate(AiTaskType.Chat, DataClassification.Private, true), decision);
    }
}
