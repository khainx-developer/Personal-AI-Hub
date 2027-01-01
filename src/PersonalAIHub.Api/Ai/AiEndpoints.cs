using System.Diagnostics;
using PersonalAIHub.Application.Ai;

namespace PersonalAIHub.Api.Ai;

public static class AiEndpoints
{
    public static IEndpointRouteBuilder MapAiEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/ai/chat", ChatAsync).RequireAuthorization();
        return app;
    }

    private static async Task<IResult> ChatAsync(
        ChatRequest request,
        AiGateway gateway,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("PersonalAIHub.Api.Ai.Chat");
        var started = time.GetTimestamp();

        var result = await gateway.ChatAsync(request.Prompt, cancellationToken);

        var (status, provider, model, response) = Map(result);
        // Only metadata is logged: the prompt and the reply never reach a logger.
        logger.LogInformation(
            "AI chat {TaskType} via {Provider}/{Model} finished with {Status} in {DurationMs} ms",
            "Chat", provider, model, status, time.GetElapsedTime(started).TotalMilliseconds);
        return response;
    }

    // The single place that maps a gateway result to an HTTP status.
    private static (int Status, string? Provider, string? Model, IResult Response) Map(ChatResult result) => result switch
    {
        Replied r => (StatusCodes.Status200OK, r.Provider, r.Model,
            Results.Ok(new ChatResponse(r.Reply, r.Provider, r.Model, r.Truncated))),
        InvalidPrompt i => (StatusCodes.Status400BadRequest, null, null,
            Results.Problem(title: "Invalid prompt", detail: i.Reason, statusCode: StatusCodes.Status400BadRequest)),
        NoRoute n => (StatusCodes.Status422UnprocessableEntity, null, null,
            Results.Problem(title: "No model route", detail: n.Reason, statusCode: StatusCodes.Status422UnprocessableEntity)),
        Failed { Kind: ChatFailureKind.Unavailable } f => (StatusCodes.Status503ServiceUnavailable, f.Provider, f.Model,
            Results.Problem(title: "The model runtime is unavailable", statusCode: StatusCodes.Status503ServiceUnavailable)),
        Failed { Kind: ChatFailureKind.Timeout } f => (StatusCodes.Status504GatewayTimeout, f.Provider, f.Model,
            Results.Problem(title: "The model runtime timed out", statusCode: StatusCodes.Status504GatewayTimeout)),
        Failed f => (StatusCodes.Status502BadGateway, f.Provider, f.Model,
            Results.Problem(title: "The model runtime returned an invalid response", statusCode: StatusCodes.Status502BadGateway)),
        _ => throw new UnreachableException(),
    };
}

public sealed record ChatRequest(string? Prompt);

public sealed record ChatResponse(string Reply, string Provider, string Model, bool Truncated);
