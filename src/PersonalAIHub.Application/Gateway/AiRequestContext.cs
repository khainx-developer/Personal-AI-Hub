using PersonalAIHub.Domain.Gateway;

namespace PersonalAIHub.Application.Gateway;

public enum OutputKind
{
    Text,
    Structured,
    OpenReasoning,
}

[Flags]
public enum ComplexityFlags
{
    None = 0,
    ExplainInDepth = 1,
    DoubleCheck = 2,
}

public sealed record AiRequestContext(
    AiTaskType TaskType,
    int EstimatedTokens = 0,
    int SourceCount = 0,
    OutputKind Output = OutputKind.Text,
    ComplexityFlags Flags = ComplexityFlags.None,
    double? RetrievalConfidence = null,
    double? RecentFailureRate = null);
