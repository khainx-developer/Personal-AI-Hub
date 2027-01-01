using Microsoft.EntityFrameworkCore;
using PersonalAIHub.Application.TestRecords;
using PersonalAIHub.Domain.TestRecords;
using PersonalAIHub.Infrastructure.Persistence;

namespace PersonalAIHub.Infrastructure.TestRecords;

internal sealed class EfTestRecordStore(AppDbContext db) : ITestRecordStore
{
    public async Task AddAsync(TestRecord record, CancellationToken ct)
    {
        db.TestRecords.Add(record);
        await db.SaveChangesAsync(ct);
    }

    public Task<TestRecord?> FindAsync(TestRecordId id, CancellationToken ct) =>
        db.TestRecords.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
}
