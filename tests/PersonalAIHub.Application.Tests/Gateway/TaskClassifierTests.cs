using PersonalAIHub.Application.Gateway;
using PersonalAIHub.Domain.Gateway;

namespace PersonalAIHub.Application.Tests.Gateway;

public class TaskClassifierTests
{
    private static TaskClassifier Create() =>
        new(new HeuristicComplexityScorer(GatewayTestSupport.DefaultOptions()), GatewayTestSupport.DefaultOptions());

    public static TheoryData<AiTaskType> AllTypes() => new(Enum.GetValues<AiTaskType>());

    [Theory]
    [MemberData(nameof(AllTypes))]
    public void Declared_task_type_classifies_to_itself(AiTaskType type) =>
        Assert.Equal(type, Create().Classify(new AiRequestContext(type)).TaskType);

    [Fact]
    public void Task_types_include_speech_to_text_and_text_to_speech()
    {
        Assert.Equal(12, Enum.GetValues<AiTaskType>().Length);
        Assert.Contains(AiTaskType.SpeechToText, Enum.GetValues<AiTaskType>());
        Assert.Contains(AiTaskType.TextToSpeech, Enum.GetValues<AiTaskType>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9999)]
    public void Undefined_task_type_is_rejected(int value) =>
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Create().Classify(new AiRequestContext((AiTaskType)value)));
}
