namespace PersonalAIHub.Domain.TestRecords;

// Scaffolding for the Milestone 1 acceptance check; it has no domain meaning (ADR 0019).
public sealed class TestRecord
{
    public const int MaxTextLength = 200;

    private TestRecord()
    {
    }

    private TestRecord(TestRecordId id, string text, DateTimeOffset createdAt)
    {
        Id = id;
        Text = text;
        CreatedAt = createdAt;
    }

    public TestRecordId Id { get; private set; }

    public string Text { get; private set; } = "";

    // Always UTC.
    public DateTimeOffset CreatedAt { get; private set; }

    public static TestRecord? TryCreate(string? text, DateTimeOffset nowUtc, out string? error)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            error = "The text must not be empty.";
            return null;
        }

        if (text.Length > MaxTextLength)
        {
            error = $"The text must be at most {MaxTextLength} characters.";
            return null;
        }

        error = null;
        // PostgreSQL keeps microseconds; cutting here makes the created record equal the stored one.
        var utc = nowUtc.ToUniversalTime();
        var createdAt = utc.AddTicks(-(utc.Ticks % (TimeSpan.TicksPerMillisecond / 1000)));
        return new TestRecord(new TestRecordId(Guid.NewGuid()), text, createdAt);
    }
}
