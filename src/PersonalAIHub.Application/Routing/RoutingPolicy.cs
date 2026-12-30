using PersonalAIHub.Domain.Routing;

namespace PersonalAIHub.Application.Routing;

public sealed class RoutingPolicy : IRoutingPolicy
{
    public PolicyDecision Evaluate(AiTaskType taskType, DataClassification? classification, bool ruleCloudAllowed)
    {
        var effective = classification ?? DataClassification.Private;

        if (effective == DataClassification.Sensitive)
        {
            return new PolicyDecision(false, effective, "Sensitive content stays on the home host.");
        }

        if (taskType == AiTaskType.SensitiveDocumentAnalysis)
        {
            return new PolicyDecision(false, effective, "Sensitive document analysis stays on the home host.");
        }

        return ruleCloudAllowed
            ? new PolicyDecision(true, effective, "Private content; the rule allows cloud use.")
            : new PolicyDecision(false, effective, "Private content; the rule does not allow cloud use.");
    }
}
