namespace PersonalAIHub.Api.Auth;

internal sealed class AdminAuthOptions
{
    public const string UsernameSetting = "ADMIN_USERNAME";
    public const string PasswordHashSetting = "ADMIN_PASSWORD_HASH";

    public string Username { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;
}
