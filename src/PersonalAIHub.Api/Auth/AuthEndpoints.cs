using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace PersonalAIHub.Api.Auth;

public static class AuthEndpoints
{
    public const string SessionCookieName = "pah_session";
    public const string LoginRateLimitPolicy = "admin-login";
    public const string AuthenticationScheme = "pah-session";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/login", LoginAsync)
            .RequireRateLimiting(LoginRateLimitPolicy);
        app.MapGet("/api/auth/session", CheckSession);
        app.MapPost("/api/auth/logout", Logout);
        return app;
    }

    private static async Task<IResult> LoginAsync(
        HttpContext context,
        IOptions<AdminAuthOptions> options,
        AdminSessionStore sessions,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("PersonalAIHub.Api.Auth.Login");
        var admin = options.Value;

        LoginRequest? request = null;
        try
        {
            request = await context.Request.ReadFromJsonAsync<LoginRequest>(cancellationToken);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // A malformed body is treated like wrong credentials.
        }

        // Always do the full verification so timing does not reveal which part was wrong.
        var usernameOk = FixedTimeTextEquals(request?.Username ?? string.Empty, admin.Username);
        var passwordOk = PasswordHasher.Verify(request?.Password ?? string.Empty, admin.PasswordHash);

        if (!usernameOk || !passwordOk)
        {
            logger.LogWarning("Admin login failed");
            return Results.Problem(
                title: "Sign-in failed",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        context.Response.Cookies.Append(SessionCookieName, sessions.Create(), new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            Secure = context.Request.IsHttps,
            Path = "/",
        });
        logger.LogInformation("Admin login succeeded");
        return Results.NoContent();
    }

    private static IResult CheckSession(HttpContext context, AdminSessionStore sessions)
    {
        // Session state must not be served from a shared cache.
        context.Response.Headers.CacheControl = "no-store";
        var token = ReadSessionToken(context);
        if (!string.IsNullOrEmpty(token) && sessions.IsValid(token))
        {
            return Results.NoContent();
        }

        return Results.Problem(
            title: "Not signed in",
            statusCode: StatusCodes.Status401Unauthorized);
    }

    internal static string? ReadSessionToken(HttpContext context) => context.Request.Cookies[SessionCookieName];

    private static IResult Logout(HttpContext context, AdminSessionStore sessions, ILoggerFactory loggerFactory)
    {
        var token = ReadSessionToken(context);
        if (!string.IsNullOrEmpty(token))
        {
            sessions.Remove(token);
        }

        context.Response.Cookies.Delete(SessionCookieName, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            Secure = context.Request.IsHttps,
            Path = "/",
        });
        context.Response.Headers.CacheControl = "no-store";
        loggerFactory.CreateLogger("PersonalAIHub.Api.Auth.Login").LogInformation("Admin logout");
        return Results.NoContent();
    }

    private static bool FixedTimeTextEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(a)), SHA256.HashData(Encoding.UTF8.GetBytes(b)));
}

internal sealed record LoginRequest(string? Username, string? Password);
