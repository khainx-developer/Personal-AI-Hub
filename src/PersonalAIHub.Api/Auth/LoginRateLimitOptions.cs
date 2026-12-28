namespace PersonalAIHub.Api.Auth;

internal sealed class LoginRateLimitOptions
{
    public const string SectionName = "AdminLoginRateLimit";
    public const int DefaultPermitLimit = 5;
    public static readonly TimeSpan DefaultWindow = TimeSpan.FromMinutes(1);

    public int PermitLimit { get; set; } = DefaultPermitLimit;

    public TimeSpan Window { get; set; } = DefaultWindow;
}
