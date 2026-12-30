using Microsoft.Extensions.Logging;
using PersonalAIHub.Migrator;

using var loggerFactory = LoggerFactory.Create(builder => builder.AddSimpleConsole());
var runner = new MigrationRunner(loggerFactory.CreateLogger<MigrationRunner>());
var connectionString = ConnectionStringSource.Resolve(args, Environment.GetEnvironmentVariable);

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

return await runner.RunAsync(connectionString, cts.Token);
