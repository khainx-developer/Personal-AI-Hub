using System.Net;
using System.Net.Http.Json;

namespace PersonalAIHub.Api.Tests;

public sealed class ProtectedRouteTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<HttpResponseMessage> GetProtectedAsync(HttpClient client, string? cookie)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/test/protected");
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        return await client.SendAsync(request, Ct);
    }

    private static async Task<string> SignInAsync(HttpClient client)
    {
        using var login = await client.PostAsJsonAsync("/api/auth/login",
            new { username = AuthTestFactory.Username, password = AuthTestFactory.Password }, Ct);
        return login.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
    }

    private static async Task AssertRejectedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.DoesNotContain("protected-payload", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_a_cookie_returns_401()
    {
        using var factory = new AuthTestFactory { MapTestProtectedRoute = true };
        using var client = factory.CreateClient();

        using var response = await GetProtectedAsync(client, null);

        await AssertRejectedAsync(response);
    }

    [Fact]
    public async Task With_an_unknown_token_returns_401()
    {
        using var factory = new AuthTestFactory { MapTestProtectedRoute = true };
        using var client = factory.CreateClient();

        using var response = await GetProtectedAsync(client, "pah_session=unknown-token");

        await AssertRejectedAsync(response);
    }

    [Fact]
    public async Task With_an_expired_token_returns_401()
    {
        var time = new ManualTimeProvider();
        using var factory = new AuthTestFactory { MapTestProtectedRoute = true, TimeProviderOverride = time };
        using var client = factory.CreateClient();
        var cookie = await SignInAsync(client);
        time.Advance(TimeSpan.FromHours(8) + TimeSpan.FromSeconds(1));

        using var response = await GetProtectedAsync(client, cookie);

        await AssertRejectedAsync(response);
    }

    [Fact]
    public async Task With_a_logged_out_token_returns_401()
    {
        using var factory = new AuthTestFactory { MapTestProtectedRoute = true };
        using var client = factory.CreateClient();
        var cookie = await SignInAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        request.Headers.Add("Cookie", cookie);
        using var logout = await client.SendAsync(request, Ct);

        using var response = await GetProtectedAsync(client, cookie);

        await AssertRejectedAsync(response);
    }

    [Fact]
    public async Task With_a_valid_session_returns_200()
    {
        using var factory = new AuthTestFactory { MapTestProtectedRoute = true };
        using var client = factory.CreateClient();
        var cookie = await SignInAsync(client);

        using var response = await GetProtectedAsync(client, cookie);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Health_endpoints_stay_open_without_a_session()
    {
        using var factory = new AuthTestFactory { MapTestProtectedRoute = true };
        using var client = factory.CreateClient();

        using var live = await client.GetAsync("/health/live", Ct);
        using var ready = await client.GetAsync("/health/ready", Ct);

        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, ready.StatusCode);
    }
}
