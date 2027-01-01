using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using PersonalAIHub.Application.Ai;
using PersonalAIHub.Application.Routing;
using PersonalAIHub.Infrastructure.Health;

namespace PersonalAIHub.Infrastructure.Ai;

internal sealed class OllamaChatProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<OllamaOptions> ollama,
    IOptions<OllamaChatOptions> chat) : IChatProvider
{
    public const string HttpClientName = "ollama-chat";

    // A non-streamed reply is one JSON document; anything bigger is not a chat reply.
    public const int MaxResponseBytes = 4 * 1024 * 1024;

    public string Name => ModelRouter.LocalProvider;

    public async Task<ChatCompletion> CompleteAsync(string model, string prompt, CancellationToken ct)
    {
        var baseUrl = ollama.Value.Url;
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new ChatProviderException(ChatFailureKind.Unavailable, "Ollama is not configured.");
        }

        var uri = new Uri(baseUrl.TrimEnd('/') + "/api/chat");
        var payload = new
        {
            model,
            messages = new[] { new { role = "user", content = prompt } },
            stream = false,
        };

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(chat.Value.RequestTimeout);
        try
        {
            using var client = httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.PostAsJsonAsync(uri, payload, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw new ChatProviderException(ChatFailureKind.BadResponse, "Ollama returned a non-success status.");
            }

            var body = await ReadBoundedAsync(response.Content, timeout.Token);
            return new ChatCompletion(ExtractContent(body));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException ex)
        {
            throw new ChatProviderException(ChatFailureKind.Timeout, "Ollama did not answer in time.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ChatProviderException(ChatFailureKind.Unavailable, "Ollama is not reachable.", ex);
        }
    }

    private static async Task<byte[]> ReadBoundedAsync(HttpContent content, CancellationToken ct)
    {
        if (content.Headers.ContentLength > MaxResponseBytes)
        {
            throw new ChatProviderException(ChatFailureKind.BadResponse, "Ollama reply is too large.");
        }

        await using var stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > MaxResponseBytes)
            {
                throw new ChatProviderException(ChatFailureKind.BadResponse, "Ollama reply is too large.");
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static string ExtractContent(byte[] body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("message", out var message)
                && message.ValueKind == JsonValueKind.Object
                && message.TryGetProperty("content", out var content)
                && content.ValueKind == JsonValueKind.String
                && content.GetString() is { Length: > 0 } text)
            {
                return text;
            }
        }
        catch (JsonException)
        {
            // Falls through to the same error as a missing field; the body is never echoed.
        }

        throw new ChatProviderException(ChatFailureKind.BadResponse, "Ollama reply has no message content.");
    }
}
