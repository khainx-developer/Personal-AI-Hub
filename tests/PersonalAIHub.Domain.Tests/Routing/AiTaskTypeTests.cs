using PersonalAIHub.Domain.Routing;

namespace PersonalAIHub.Domain.Tests.Routing;

public sealed class AiTaskTypeTests
{
    [Fact]
    public void Voice_task_types_exist_and_are_distinct()
    {
        Assert.NotEqual(AiTaskType.SpeechToText, AiTaskType.TextToSpeech);
        Assert.Contains(AiTaskType.SpeechToText, Enum.GetValues<AiTaskType>());
        Assert.Contains(AiTaskType.TextToSpeech, Enum.GetValues<AiTaskType>());
    }

    [Fact]
    public void Private_is_the_default_classification()
    {
        Assert.Equal(DataClassification.Private, default(DataClassification));
    }
}
