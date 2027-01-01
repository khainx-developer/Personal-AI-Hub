using Microsoft.EntityFrameworkCore;
using PersonalAIHub.Application.Routing;
using PersonalAIHub.Infrastructure.Persistence;

namespace PersonalAIHub.Migrator;

internal static class LocalChatRouteSeeder
{
    // Provisional, unbenchmarked initial route: it has not been run against the evaluation set (design 7.7).
    // Changing this default later needs that set first. Must match deploy/backup/models.txt.
    public const string Model = "qwen2.5:3b";

    // ON CONFLICT DO NOTHING keeps an operator's edits: an edited rule row is not overwritten and a disabled
    // capability stays disabled. A deleted capability row is re-created.
    public static async Task SeedAsync(AppDbContext db, CancellationToken ct)
    {
        var provider = ModelRouter.LocalProvider;
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO routing_rules (id, task_type, default_provider, default_model, cloud_allowed)
            VALUES ({Guid.CreateVersion7()}, 'Chat', {provider}, {Model}, false)
            ON CONFLICT DO NOTHING
            """, ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO model_capabilities (id, provider, model_name, capability, enabled)
            VALUES ({Guid.CreateVersion7()}, {provider}, {Model}, 'Chat', true)
            ON CONFLICT DO NOTHING
            """, ct);
    }
}
