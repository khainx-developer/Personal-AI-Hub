using PersonalAIHub.Application.TestRecords;
using PersonalAIHub.Domain.TestRecords;

namespace PersonalAIHub.Application.Tests.TestRecords;

public sealed class TestRecordServiceTests
{
    private sealed class FakeStore : ITestRecordStore
    {
        public List<TestRecord> Added { get; } = [];

        public Task AddAsync(TestRecord record, CancellationToken ct)
        {
            Added.Add(record);
            return Task.CompletedTask;
        }

        public Task<TestRecord?> FindAsync(TestRecordId id, CancellationToken ct) =>
            Task.FromResult(Added.FirstOrDefault(r => r.Id == id));
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private readonly FakeStore _store = new();
    private readonly FixedTime _time = new(new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));

    private TestRecordService Service() => new(_store, _time);

    [Fact]
    public async Task Valid_text_is_stored_once_with_the_current_time()
    {
        var result = await Service().CreateAsync("placeholder record", TestContext.Current.CancellationToken);

        var created = Assert.IsType<Created>(result);
        var stored = Assert.Single(_store.Added);
        Assert.Same(created.Record, stored);
        Assert.Equal(_time.GetUtcNow(), stored.CreatedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task Invalid_text_is_not_stored(string? text)
    {
        var result = await Service().CreateAsync(text, TestContext.Current.CancellationToken);

        Assert.IsType<InvalidText>(result);
        Assert.Empty(_store.Added);
    }

    [Fact]
    public async Task An_unknown_id_is_not_found_and_stores_nothing()
    {
        var result = await Service().GetAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);

        Assert.IsType<NotFound>(result);
        Assert.Empty(_store.Added);
    }

    [Fact]
    public async Task A_stored_record_is_found()
    {
        var created = Assert.IsType<Created>(await Service().CreateAsync("placeholder record", TestContext.Current.CancellationToken));

        var result = await Service().GetAsync(created.Record.Id.Value, TestContext.Current.CancellationToken);

        Assert.Same(created.Record, Assert.IsType<Found>(result).Record);
    }
}
