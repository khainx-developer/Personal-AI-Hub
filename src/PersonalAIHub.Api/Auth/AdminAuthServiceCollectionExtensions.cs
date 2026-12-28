using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace PersonalAIHub.Api.Auth;

public static class AdminAuthServiceCollectionExtensions
{
    public static IServiceCollection AddAdminAuth(this IServiceCollection services, IConfiguration configuration)
    {
        // Read lazily so settings added after this call (for example by a test host) are still seen.
        services.AddOptions<AdminAuthOptions>()
            .Configure(o =>
            {
                o.Username = configuration[AdminAuthOptions.UsernameSetting] ?? string.Empty;
                o.PasswordHash = configuration[AdminAuthOptions.PasswordHashSetting] ?? string.Empty;
            })
            .Validate(o => !string.IsNullOrWhiteSpace(o.Username),
                $"{AdminAuthOptions.UsernameSetting} is not set.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.PasswordHash),
                $"{AdminAuthOptions.PasswordHashSetting} is not set.")
            .Validate(o => string.IsNullOrWhiteSpace(o.PasswordHash) || PasswordHasher.IsValidFormat(o.PasswordHash),
                $"{AdminAuthOptions.PasswordHashSetting} is not a valid pbkdf2-sha256 hash.")
            .ValidateOnStart();

        services.AddOptions<LoginRateLimitOptions>()
            .Bind(configuration.GetSection(LoginRateLimitOptions.SectionName))
            .Validate(o => o.PermitLimit >= 1,
                $"{LoginRateLimitOptions.SectionName}:PermitLimit must be at least 1.")
            .Validate(o => o.Window > TimeSpan.Zero,
                $"{LoginRateLimitOptions.SectionName}:Window must be greater than zero.")
            .ValidateOnStart();

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(AuthEndpoints.LoginRateLimitPolicy, httpContext =>
            {
                var options = httpContext.RequestServices.GetRequiredService<IOptions<LoginRateLimitOptions>>().Value;
                // Behind a reverse proxy every client shares the proxy address; forwarded headers are not trusted here.
                var clientKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                return RateLimitPartition.GetFixedWindowLimiter(clientKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = options.PermitLimit,
                    Window = options.Window,
                    QueueLimit = 0,
                });
            });

            limiter.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("PersonalAIHub.Api.Auth.Login")
                    .LogWarning("Admin login rate limit reached");

                await Results.Problem(
                        title: "Too many sign-in attempts",
                        statusCode: StatusCodes.Status429TooManyRequests)
                    .ExecuteAsync(context.HttpContext);
            };
        });

        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, AdminSessionAuthenticationHandler>(
                AuthEndpoints.AuthenticationScheme, _ => { });
        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(new AuthorizationPolicyBuilder(AuthEndpoints.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .Build());

        services.AddSingleton<AdminSessionStore>();
        return services;
    }

    public static IApplicationBuilder UseAdminAuth(this IApplicationBuilder app)
    {
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        return app;
    }
}
