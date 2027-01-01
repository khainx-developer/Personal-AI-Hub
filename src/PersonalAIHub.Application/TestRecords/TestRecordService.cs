using PersonalAIHub.Domain.TestRecords;

namespace PersonalAIHub.Application.TestRecords;

public sealed class TestRecordService(ITestRecordStore store, TimeProvider time)
{
    public async Task<CreateTestRecordResult> CreateAsync(string? text, CancellationToken ct)
    {
        var record = TestRecord.TryCreate(text, time.GetUtcNow(), out var error);
        if (record is null)
        {
            return new InvalidText(error!);
        }

        await store.AddAsync(record, ct);
        return new Created(record);
    }

    public async Task<GetTestRecordResult> GetAsync(Guid id, CancellationToken ct)
    {
        var record = await store.FindAsync(new TestRecordId(id), ct);
        return record is null ? new NotFound() : new Found(record);
    }
}
