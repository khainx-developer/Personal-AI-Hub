namespace PersonalAIHub.Domain.Gateway;

public static class TaskCapabilityMap
{
    // One entry per task type, so adding a task type is a new row here and never a new branch in the router.
    public static IReadOnlyDictionary<AiTaskType, ModelCapability> All { get; } =
        new Dictionary<AiTaskType, ModelCapability>
        {
            [AiTaskType.Embedding] = ModelCapability.Embedding,
            [AiTaskType.Ocr] = ModelCapability.Ocr,
            [AiTaskType.Classification] = ModelCapability.TextGeneration,
            [AiTaskType.SimpleExtraction] = ModelCapability.TextGeneration,
            [AiTaskType.RoutineSummary] = ModelCapability.TextGeneration,
            [AiTaskType.ComplexReasoning] = ModelCapability.TextGeneration,
            [AiTaskType.MultiDocumentSynthesis] = ModelCapability.TextGeneration,
            [AiTaskType.SensitiveDocumentAnalysis] = ModelCapability.TextGeneration,
            [AiTaskType.SmartHomeCommand] = ModelCapability.TextGeneration,
            [AiTaskType.Chat] = ModelCapability.TextGeneration,
            [AiTaskType.SpeechToText] = ModelCapability.Transcription,
            [AiTaskType.TextToSpeech] = ModelCapability.SpeechSynthesis,
        };

    public static ModelCapability RequiredFor(AiTaskType type) =>
        All.TryGetValue(type, out var capability)
            ? capability
            : throw new ArgumentOutOfRangeException(nameof(type), type, "Undefined task type.");
}
