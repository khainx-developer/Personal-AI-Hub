using Microsoft.Extensions.Options;
using PersonalAIHub.Domain.Gateway;

namespace PersonalAIHub.Application.Gateway;

internal sealed class TaskClassifier(IComplexityScorer scorer, IOptions<ComplexityScorerOptions> options) : ITaskClassifier
{
    public Classification Classify(AiRequestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        // Callers declare the task type (design 7.2); an undefined value is rejected, never defaulted.
        if (!Enum.IsDefined(context.TaskType))
        {
            throw new ArgumentOutOfRangeException(nameof(context), context.TaskType, "Undefined task type.");
        }

        var score = scorer.Score(context);
        var o = options.Value;
        var tier = score < o.LowThreshold ? ComplexityTier.Low
            : score > o.HighThreshold ? ComplexityTier.High
            : ComplexityTier.Medium;
        return new Classification(context.TaskType, tier, score);
    }
}
