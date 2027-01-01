using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PersonalAIHub.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace PersonalAIHub.Api.Tests.TestRecords;

// One fresh container per class; the connection string is always the container's, never a configured one.
public sealed class TestRecordFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public AuthTestFactory Factory { get; private set; } = null!;

    public string ConnectionString => _postgres.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync(TestContext.Current.CancellationToken);
        Factory = new AuthTestFactory { ExtraConfig = new Dictionary<string, string?> { ["ConnectionStrings:Postgres"] = ConnectionString } };
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

public sealed class TestRecordEndpointTests(TestRecordFixture fixture) : IClassFixture<TestRecordFixture>
{
    private const string Route = "/api/smoke/test-records";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> SignedInAsync()
    {
        var client = fixture.Factory.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/auth/login",
            new { username = AuthTestFactory.Username, password = AuthTestFactory.Password }, Ct);
        client.DefaultRequestHeaders.Add("Cookie", login.Headers.GetValues("Set-Cookie").Single().Split(';')[0]);
        return client;
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string json) =>
        client.PostAsync(Route, new StringContent(json, Encoding.UTF8, "application/json"), Ct);

    private static string TextJson(string? text) => JsonSerializer.Serialize(new { text });

    private async Task<long> CountAsync()
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand("SELECT count(*) FROM test_records", connection);
        return (long)(await command.ExecuteScalarAsync(Ct))!;
    }

    [Fact]
    public async Task A_posted_record_can_be_read_back()
    {
        using var client = await SignedInAsync();
        var text = "placeholder record " + Guid.NewGuid().ToString("N");
        var before = await CountAsync();

        using var created = await PostAsync(client, TextJson(text));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync(Ct)).RootElement;
        var id = body.GetProperty("id").GetGuid();
        Assert.Equal($"{Route}/{id}", created.Headers.Location?.OriginalString);
        Assert.Equal(before + 1, await CountAsync());

        using var fetched = await client.GetAsync(Route + "/" + id, Ct);

        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
        var read = JsonDocument.Parse(await fetched.Content.ReadAsStringAsync(Ct)).RootElement;
        Assert.Equal(text, read.GetProperty("text").GetString());
        Assert.Equal(body.GetProperty("createdAt").GetDateTimeOffset(), read.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(TimeSpan.Zero, read.GetProperty("createdAt").GetDateTimeOffset().Offset);
        Assert.Equal(text, await ScalarTextAsync(id));
    }

    private async Task<string?> ScalarTextAsync(Guid id)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand("SELECT text FROM test_records WHERE id = @id", connection);
        command.Parameters.AddWithValue("id", id);
        return (string?)await command.ExecuteScalarAsync(Ct);
    }

    [Fact]
    public async Task An_unknown_id_is_404_and_stores_nothing()
    {
        using var client = await SignedInAsync();
        var before = await CountAsync();

        using var response = await client.GetAsync(Route + "/" + Guid.NewGuid(), Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(before, await CountAsync());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"text":null}""")]
    [InlineData("""{"text":""}""")]
    [InlineData("""{"text":"   "}""")]
    [InlineData("null")]
    public async Task Missing_or_blank_text_is_400(string json)
    {
        using var client = await SignedInAsync();
        var before = await CountAsync();

        using var response = await PostAsync(client, json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("problem+json", response.Content.Headers.ContentType?.MediaType, StringComparison.Ordinal);
        Assert.Equal(before, await CountAsync());
    }

    [Fact]
    public async Task Text_over_200_characters_is_400()
    {
        using var client = await SignedInAsync();
        var before = await CountAsync();

        using var response = await PostAsync(client, TextJson(new string('a', 201)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(before, await CountAsync());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    public async Task Text_of_the_boundary_lengths_is_accepted(int length)
    {
        using var client = await SignedInAsync();

        using var response = await PostAsync(client, TextJson(new string('b', length)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Both_routes_need_a_session()
    {
        using var client = fixture.Factory.CreateClient();

        using var post = await PostAsync(client, TextJson("placeholder record"));
        using var get = await client.GetAsync(Route + "/" + Guid.NewGuid(), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, post.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, get.StatusCode);
    }
}
