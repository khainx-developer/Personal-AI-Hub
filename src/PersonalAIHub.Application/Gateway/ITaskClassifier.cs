namespace PersonalAIHub.Application.Gateway;

public interface ITaskClassifier
{
    /// <exception cref="ArgumentOutOfRangeException">The declared task type is not a defined value.</exception>
    Classification Classify(AiRequestContext context);
}
