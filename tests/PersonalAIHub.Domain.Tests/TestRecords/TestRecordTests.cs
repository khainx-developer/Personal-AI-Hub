using PersonalAIHub.Domain.TestRecords;

namespace PersonalAIHub.Domain.Tests.TestRecords;

public sealed class TestRecordTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 12, 0, 0, TimeSpan.FromHours(7));

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    public void Valid_text_creates_a_record_stamped_in_utc(int length)
    {
        var record = TestRecord.TryCreate(new string('a', length), Now, out var error);

        Assert.NotNull(record);
        Assert.Null(error);
        Assert.Equal(length, record.Text.Length);
        Assert.Equal(TimeSpan.Zero, record.CreatedAt.Offset);
        Assert.Equal(Now.UtcDateTime, record.CreatedAt.UtcDateTime);
    }

    [Fact]
    public void Creation_time_is_cut_to_microseconds_as_the_database_stores_it()
    {
        var record = TestRecord.TryCreate("a", Now.AddTicks(7), out _);

        Assert.NotNull(record);
        Assert.Equal(0, record.CreatedAt.Ticks % 10);
        Assert.Equal(Now.UtcDateTime, record.CreatedAt.UtcDateTime);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_text_is_rejected(string? text)
    {
        Assert.Null(TestRecord.TryCreate(text, Now, out var error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void Text_over_the_limit_is_rejected()
    {
        Assert.Null(TestRecord.TryCreate(new string('a', 201), Now, out var error));
        Assert.False(string.IsNullOrEmpty(error));
    }
}
