using Microsoft.Extensions.Logging;
using PersonalAIHub.Migrator;

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

using var loggerFactory = LoggerFactory.Create(b => b.AddSimpleConsole(o => o.SingleLine = true));
var logger = loggerFactory.CreateLogger("PersonalAIHub.Migrator");

return await MigrationRunner.RunAsync(
    Environment.GetEnvironmentVariable(MigrationRunner.ConnectionStringVariable), logger, cts.Token);
