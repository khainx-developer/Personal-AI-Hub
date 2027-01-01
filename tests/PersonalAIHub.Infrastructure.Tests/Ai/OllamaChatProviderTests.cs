using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using PersonalAIHub.Application.Ai;
using PersonalAIHub.Infrastructure.Ai;
using PersonalAIHub.Infrastructure.Health;

namespace PersonalAIHub.Infrastructure.Tests.Ai;

public sealed class OllamaChatProviderTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        public List<(Uri? Uri, string Body)> Requests { get; } = [];

        public CancellationToken LastToken { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastToken = cancellationToken;
            Requests.Add((request.RequestUri, request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken)));
            return await respond(request, cancellationToken);
        }
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };
    }

    private static OllamaChatProvider Build(StubHandler handler, string? url = "http://ollama.test:11434/",
        TimeSpan? timeout = null) =>
        new(new Factory(handler),
            Options.Create(new OllamaOptions { Url = url }),
            Options.Create(new OllamaChatOptions { RequestTimeout = timeout ?? TimeSpan.FromSeconds(30) }));

    private static StubHandler Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new((_, _) => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") }));

    [Fact]
    public async Task Posts_the_chat_request_and_reads_message_content()
    {
        var handler = Json("""{"model":"m","message":{"role":"assistant","content":"hello there"},"done":true}""");

        var completion = await Build(handler).CompleteAsync("qwen2.5:3b", "hi", Ct);

        Assert.Equal("hello there", completion.Text);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("http://ollama.test:11434/api/chat", request.Uri!.ToString());
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal("qwen2.5:3b", body.RootElement.GetProperty("model").GetString());
        Assert.False(body.RootElement.GetProperty("stream").GetBoolean());
        var message = Assert.Single(body.RootElement.GetProperty("messages").EnumerateArray());
        Assert.Equal("user", message.GetProperty("role").GetString());
        Assert.Equal("hi", message.GetProperty("content").GetString());
    }

    [Fact]
    public void Provider_name_is_the_local_provider()
    {
        Assert.Equal("ollama", Build(Json("{}")).Name);
    }

    [Fact]
    public async Task Empty_url_is_unavailable_and_sends_nothing()
    {
        var handler = Json("{}");

        var ex = await Assert.ThrowsAsync<ChatProviderException>(() => Build(handler, url: "").CompleteAsync("m", "p", Ct));

        Assert.Equal(ChatFailureKind.Unavailable, ex.Kind);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Connection_failure_is_unavailable()
    {
        var handler = new StubHandler((_, _) => throw new HttpRequestException("refused"));

        var ex = await Assert.ThrowsAsync<ChatProviderException>(() => Build(handler).CompleteAsync("m", "p", Ct));

        Assert.Equal(ChatFailureKind.Unavailable, ex.Kind);
    }

    [Fact]
    public async Task Hanging_server_times_out_after_the_configured_time()
    {
        var handler = new StubHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage();
        });

        var started = DateTime.UtcNow;
        var ex = await Assert.ThrowsAsync<ChatProviderException>(
            () => Build(handler, timeout: TimeSpan.FromMilliseconds(200)).CompleteAsync("m", "p", Ct));

        Assert.Equal(ChatFailureKind.Timeout, ex.Kind);
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(10));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, """{"error":"x"}""")]
    [InlineData(HttpStatusCode.NotFound, """{"error":"model not found"}""")]
    [InlineData(HttpStatusCode.OK, "not json")]
    [InlineData(HttpStatusCode.OK, "{}")]
    [InlineData(HttpStatusCode.OK, """{"message":{}}""")]
    [InlineData(HttpStatusCode.OK, """{"message":{"content":5}}""")]
    [InlineData(HttpStatusCode.OK, """{"message":{"content":""}}""")]
    [InlineData(HttpStatusCode.OK, "[]")]
    public async Task Bad_status_or_body_is_a_bad_response(HttpStatusCode status, string body)
    {
        var ex = await Assert.ThrowsAsync<ChatProviderException>(() => Build(Json(body, status)).CompleteAsync("m", "p", Ct));

        Assert.Equal(ChatFailureKind.BadResponse, ex.Kind);
    }

    [Fact]
    public async Task Oversized_body_is_a_bad_response()
    {
        var big = new string('a', OllamaChatProvider.MaxResponseBytes + 10);
        var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(big, Encoding.UTF8, "application/json"),
        }));

        var ex = await Assert.ThrowsAsync<ChatProviderException>(() => Build(handler).CompleteAsync("m", "p", Ct));

        Assert.Equal(ChatFailureKind.BadResponse, ex.Kind);
    }

    [Fact]
    public async Task Cancelling_the_caller_token_cancels_the_outgoing_request()
    {
        using var cts = new CancellationTokenSource();
        var reachedHandler = new TaskCompletionSource();
        var handler = new StubHandler(async (_, ct) =>
        {
            reachedHandler.SetResult();
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage();
        });

        var call = Build(handler).CompleteAsync("m", "p", cts.Token);
        await reachedHandler.Task.WaitAsync(Ct);
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
        Assert.True(handler.LastToken.IsCancellationRequested);
    }

    [Fact]
    public async Task Exception_messages_do_not_contain_the_prompt()
    {
        const string prompt = "unique-secret-prompt-7731";
        var ex = await Assert.ThrowsAsync<ChatProviderException>(
            () => Build(Json("nope", HttpStatusCode.BadGateway)).CompleteAsync("m", prompt, Ct));

        Assert.DoesNotContain(prompt, ex.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Live_smoke_test_runs_only_when_an_ollama_url_is_configured()
    {
        var url = Environment.GetEnvironmentVariable("Ollama__Url");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(url), "Ollama__Url is not set.");

        var model = Environment.GetEnvironmentVariable("Ollama__SmokeModel") ?? "qwen2.5:3b";
        using var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        var provider = new OllamaChatProvider(
            new SingleClientFactory(client),
            Options.Create(new OllamaOptions { Url = url }),
            Options.Create(new OllamaChatOptions()));

        var completion = await provider.CompleteAsync(model, "Say hello in one short sentence.", Ct);

        Assert.False(string.IsNullOrWhiteSpace(completion.Text));
    }

    private sealed class SingleClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }
}
