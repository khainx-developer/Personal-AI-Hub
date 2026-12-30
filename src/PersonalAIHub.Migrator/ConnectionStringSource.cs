namespace PersonalAIHub.Migrator;

internal static class ConnectionStringSource
{
    public const string EnvironmentVariable = "ConnectionStrings__Postgres";

    // Read only from the environment: a command-line value would show in the process list and shell history.
    public static string? Resolve(Func<string, string?> getEnvironmentVariable) =>
        getEnvironmentVariable(EnvironmentVariable);
}
