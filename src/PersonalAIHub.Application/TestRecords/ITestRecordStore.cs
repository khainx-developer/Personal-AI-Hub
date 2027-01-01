using PersonalAIHub.Domain.TestRecords;

namespace PersonalAIHub.Application.TestRecords;

public interface ITestRecordStore
{
    Task AddAsync(TestRecord record, CancellationToken ct);

    Task<TestRecord?> FindAsync(TestRecordId id, CancellationToken ct);
}
