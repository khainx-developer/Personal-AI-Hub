namespace PersonalAIHub.Migrator;

internal static class ConnectionStringSource
{
    public const string EnvironmentVariable = "ConnectionStrings__Postgres";

    // `--connection <value>` wins over the environment variable.
    public static string? Resolve(string[] args, Func<string, string?> getEnvironmentVariable)
    {
        var index = Array.IndexOf(args, "--connection");
        if (index >= 0 && index + 1 < args.Length)
        {
            return args[index + 1];
        }

        return getEnvironmentVariable(EnvironmentVariable);
    }
}
