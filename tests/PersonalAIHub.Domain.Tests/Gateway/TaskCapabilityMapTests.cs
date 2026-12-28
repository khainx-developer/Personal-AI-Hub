using PersonalAIHub.Domain.Gateway;

namespace PersonalAIHub.Domain.Tests.Gateway;

public class TaskCapabilityMapTests
{
    public static TheoryData<AiTaskType> AllTypes() => new(Enum.GetValues<AiTaskType>());

    [Theory]
    [MemberData(nameof(AllTypes))]
    public void Every_task_type_maps_to_a_defined_capability(AiTaskType type) =>
        Assert.True(Enum.IsDefined(TaskCapabilityMap.RequiredFor(type)));

    [Fact]
    public void Map_has_exactly_one_entry_per_task_type() =>
        Assert.Equal(Enum.GetValues<AiTaskType>().Order(), TaskCapabilityMap.All.Keys.Order());

    [Fact]
    public void Speech_types_map_to_speech_capabilities()
    {
        Assert.Equal(ModelCapability.Transcription, TaskCapabilityMap.RequiredFor(AiTaskType.SpeechToText));
        Assert.Equal(ModelCapability.SpeechSynthesis, TaskCapabilityMap.RequiredFor(AiTaskType.TextToSpeech));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9999)]
    public void Undefined_type_is_rejected(int value) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TaskCapabilityMap.RequiredFor((AiTaskType)value));

    [Theory]
    [InlineData("ollama", true)]
    [InlineData("OLLAMA", true)]
    [InlineData("openai", false)]
    [InlineData("", false)]
    public void Only_ollama_is_local(string provider, bool expected) =>
        Assert.Equal(expected, LocalProviders.IsLocal(provider));

    [Fact]
    public void Routing_decision_has_no_fallback_member() =>
        Assert.Equal(
            ["Model", "Provider", "TaskType", "Tier"],
            typeof(RoutingDecision).GetProperties().Select(p => p.Name).Order().ToArray());
}
