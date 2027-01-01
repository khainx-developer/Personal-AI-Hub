namespace PersonalAIHub.Application.Ai;

// A closed set: the endpoint switches over it and is the only place that maps results to status codes.
public abstract record ChatResult;

public sealed record Replied(string Reply, string Provider, string Model, bool Truncated) : ChatResult;

public sealed record InvalidPrompt(string Reason) : ChatResult;

public sealed record NoRoute(string Reason) : ChatResult;

public sealed record Failed(ChatFailureKind Kind, string Provider, string Model) : ChatResult;
