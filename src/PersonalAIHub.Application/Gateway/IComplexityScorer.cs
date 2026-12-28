namespace PersonalAIHub.Application.Gateway;

public interface IComplexityScorer
{
    /// <summary>Deterministic 0.0-1.0 score. Inputs that are missing contribute 0.</summary>
    double Score(AiRequestContext context);
}
