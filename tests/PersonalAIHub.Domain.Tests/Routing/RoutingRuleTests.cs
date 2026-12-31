using PersonalAIHub.Domain.Routing;

namespace PersonalAIHub.Domain.Tests.Routing;

public sealed class RoutingRuleTests
{
    [Fact]
    public void New_rule_defaults_CloudAllowed_to_false()
    {
        Assert.False(new RoutingRule().CloudAllowed);
    }
}
