using PersonalAIHub.Application.Routing;
using PersonalAIHub.Domain.Routing;

namespace PersonalAIHub.Application.Ai;

// The only entry point for a model call. Task type and classification are fixed here, never taken from the caller.
public sealed class AiGateway(ModelRouter router, IEnumerable<IChatProvider> providers, IChatLimits limits)
{
    public async Task<ChatResult> ChatAsync(string? prompt, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return new InvalidPrompt("The prompt must not be empty.");
        }

        if (prompt.Length > limits.MaxPromptChars)
        {
            return new InvalidPrompt($"The prompt must be at most {limits.MaxPromptChars} characters.");
        }

        var routed = await router.RouteAsync(new RouteRequest(AiTaskType.Chat, DataClassification.Private), ct);
        if (routed is not RouteResult.Routed { Decision: var decision })
        {
            return new NoRoute(((RouteResult.NoRoute)routed).Reason);
        }

        var provider = providers.FirstOrDefault(p =>
            string.Equals(p.Name, decision.Provider, StringComparison.Ordinal));
        if (provider is null)
        {
            return new NoRoute("No provider is registered for the routed provider.");
        }

        try
        {
            var completion = await provider.CompleteAsync(decision.Model, prompt, ct);
            var truncated = completion.Text.Length > limits.MaxOutputChars;
            var reply = truncated ? completion.Text[..limits.MaxOutputChars] : completion.Text;
            return new Replied(reply, decision.Provider, decision.Model, truncated);
        }
        catch (ChatProviderException ex)
        {
            return new Failed(ex.Kind, decision.Provider, decision.Model);
        }
    }
}
