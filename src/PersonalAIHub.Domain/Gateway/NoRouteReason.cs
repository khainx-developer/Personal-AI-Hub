namespace PersonalAIHub.Domain.Gateway;

public enum NoRouteReason
{
    NoRule,
    RuleDisabled,
    ModelNotFound,
    ModelDisabled,
    MissingCapability,
    ProviderNotLocal,
}
