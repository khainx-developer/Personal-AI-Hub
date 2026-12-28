namespace PersonalAIHub.Domain.Gateway;

public enum AiTaskType
{
    Embedding = 1,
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
