using PersonalAIHub.Domain.Routing;

namespace PersonalAIHub.Application.Routing;

public interface IRoutingPolicy
{
    PolicyDecision Evaluate(AiTaskType taskType, DataClassification? classification, bool ruleCloudAllowed);
}
