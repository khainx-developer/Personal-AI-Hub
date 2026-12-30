using Microsoft.EntityFrameworkCore;
using PersonalAIHub.Application.Routing;
using PersonalAIHub.Domain.Routing;
using PersonalAIHub.Infrastructure.Persistence;

namespace PersonalAIHub.Infrastructure.Routing;

internal sealed class EfRoutingRuleStore(AppDbContext db) : IRoutingRuleStore
{
    public Task<RoutingRule?> FindRuleAsync(AiTaskType taskType, CancellationToken ct) =>
        db.RoutingRules.AsNoTracking().FirstOrDefaultAsync(r => r.TaskType == taskType, ct);

    public Task<ModelCapability?> FindCapabilityAsync(
        string provider, string model, AiTaskType capability, CancellationToken ct) =>
        db.ModelCapabilities.AsNoTracking().FirstOrDefaultAsync(
            c => c.Provider == provider && c.ModelName == model && c.Capability == capability, ct);
}
