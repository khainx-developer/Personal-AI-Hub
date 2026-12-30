namespace PersonalAIHub.Domain.Routing;

// Design section 7.2 values plus the voice types. The caller declares the type; the router never infers it.
public enum AiTaskType
{
    Embedding,
    Ocr,
    Classification,
    SimpleExtraction,
    RoutineSummary,
    ComplexReasoning,
    MultiDocumentSynthesis,
    SensitiveDocumentAnalysis,
    SmartHomeCommand,
    Chat,
    SpeechToText,
    TextToSpeech,
}
