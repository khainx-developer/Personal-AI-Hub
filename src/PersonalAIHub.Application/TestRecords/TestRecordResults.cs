using PersonalAIHub.Domain.TestRecords;

namespace PersonalAIHub.Application.TestRecords;

// Closed sets: the endpoint switches over them and is the only place that maps results to status codes.
public abstract record CreateTestRecordResult;

public sealed record Created(TestRecord Record) : CreateTestRecordResult;

public sealed record InvalidText(string Reason) : CreateTestRecordResult;

public abstract record GetTestRecordResult;

public sealed record Found(TestRecord Record) : GetTestRecordResult;

public sealed record NotFound : GetTestRecordResult;
