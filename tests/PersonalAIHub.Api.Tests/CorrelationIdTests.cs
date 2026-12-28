using System.Net.Http.Json;

namespace PersonalAIHub.Api.Tests;

public sealed class CorrelationIdTests : IClassFixture<AuthTestFactory>
{
    private const string Header = "X-Correlation-ID";
    private readonly AuthTestFactory _factory;

    public CorrelationIdTests(AuthTestFactory factory) => _factory = factory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // A failed login logs from inside the endpoint, so its entries are written within the request scope.
    private static async Task<HttpResponseMessage> LoginWithAsync(AuthTestFactory factory, string? id)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { username = "nobody", password = "wrong" }),
        };
        if (id is not null)
        {
            request.Headers.TryAddWithoutValidation(Header, id);
        }

        using var client = factory.CreateClient();
        return await client.SendAsync(request, Ct);
    }

    private static string? CorrelationIdOf(CapturedLog entry) =>
        entry.Scopes.OfType<IEnumerable<KeyValuePair<string, object>>>()
            .SelectMany(s => s)
            .Where(kv => kv.Key == "CorrelationId")
            .Select(kv => kv.Value?.ToString())
            .FirstOrDefault();

    [Fact]
    public async Task Valid_incoming_id_is_echoed_and_present_in_request_logs()
    {
        using var factory = new AuthTestFactory();

        using var response = await LoginWithAsync(factory, "test-123");

        Assert.Equal("test-123", Assert.Single(response.Headers.GetValues(Header)));
        var requestLogs = factory.Logs.Entries.Where(e => e.Category == "PersonalAIHub.Api.Auth.Login").ToList();
        Assert.NotEmpty(requestLogs);
        Assert.All(requestLogs, e => Assert.Equal("test-123", CorrelationIdOf(e)));
    }

    [Fact]
    public async Task Missing_id_is_generated()
    {
        using var factory = new AuthTestFactory();

        using var response = await LoginWithAsync(factory, null);

        var id = Assert.Single(response.Headers.GetValues(Header));
        Assert.Matches("^[A-Za-z0-9_-]{1,64}$", id);
        Assert.All(factory.Logs.Entries.Where(e => e.Category == "PersonalAIHub.Api.Auth.Login"),
            e => Assert.Equal(id, CorrelationIdOf(e)));
    }

    [Fact]
    public async Task Every_response_has_an_id_including_not_found()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/missing", Ct);

        Assert.True(response.Headers.Contains(Header));
    }

    [Fact]
    public async Task Sixty_four_character_id_is_accepted()
    {
        using var factory = new AuthTestFactory();
        var id = new string('a', 64);

        using var response = await LoginWithAsync(factory, id);

        Assert.Equal(id, Assert.Single(response.Headers.GetValues(Header)));
    }

    [Theory]
    [InlineData("sixty-five", 65)]
    [InlineData("with space", 0)]
    [InlineData("semi;colon", 0)]
    [InlineData("angle<bracket", 0)]
    [InlineData("tab\there", 0)]
    [InlineData("", 0)]
    public async Task Invalid_id_is_replaced_and_never_logged(string value, int repeat)
    {
        using var factory = new AuthTestFactory();
        var rejected = repeat > 0 ? new string('b', repeat) : value;

        using var response = await LoginWithAsync(factory, rejected);

        var id = Assert.Single(response.Headers.GetValues(Header));
        Assert.NotEqual(rejected, id);
        Assert.Matches("^[A-Za-z0-9_-]{1,64}$", id);
        if (rejected.Length > 0)
        {
            Assert.DoesNotContain(factory.Logs.Entries, e =>
                e.Message.Contains(rejected, StringComparison.Ordinal)
                || e.Scopes.Any(s => s?.ToString()?.Contains(rejected, StringComparison.Ordinal) == true)
                || CorrelationIdOf(e) == rejected);
        }
    }
}
