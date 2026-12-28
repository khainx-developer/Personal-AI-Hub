using Microsoft.EntityFrameworkCore;
using PersonalAIHub.Application.Gateway;
using PersonalAIHub.Domain.Gateway;
using PersonalAIHub.Infrastructure.Persistence;

namespace PersonalAIHub.Infrastructure.Gateway;

internal sealed class RoutingRuleStore(AppDbContext db) : IRoutingRuleStore
{
    public async Task<RoutingRule?> GetRuleAsync(AiTaskType taskType, CancellationToken ct)
    {
        var name = taskType.ToString();
        var row = await db.RoutingRules.AsNoTracking().SingleOrDefaultAsync(r => r.TaskType == name, ct);
        return row is null
            ? null
            : new RoutingRule(taskType, row.Provider, row.ModelName, row.Enabled);
    }

    public async Task<IReadOnlyList<ModelCapabilityRow>> GetCapabilitiesAsync(
        string provider, string modelName, CancellationToken ct)
    {
        var rows = await db.ModelCapabilities.AsNoTracking()
            .Where(c => c.Provider == provider && c.ModelName == modelName)
            .ToListAsync(ct);

        // A capability name this build does not know is skipped, so an older host tolerates newer rows.
        return rows
            .Where(r => Enum.TryParse<ModelCapability>(r.Capability, out var parsed) && Enum.IsDefined(parsed))
            .Select(r => new ModelCapabilityRow(
                r.Provider, r.ModelName, Enum.Parse<ModelCapability>(r.Capability),
                r.MaxContextTokens, r.AvgLatencyMs, r.Enabled))
            .ToList();
    }
}
