using System.Diagnostics;
using PersonalAIHub.Application.TestRecords;

namespace PersonalAIHub.Api.TestRecords;

public static class TestRecordEndpoints
{
    public static IEndpointRouteBuilder MapTestRecordEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/smoke/test-records", CreateAsync).RequireAuthorization();
        app.MapGet("/api/smoke/test-records/{id:guid}", GetAsync).RequireAuthorization();
        return app;
    }

    private static async Task<IResult> CreateAsync(
        TestRecordRequest? request, TestRecordService service, CancellationToken cancellationToken) =>
        Map(await service.CreateAsync(request?.Text, cancellationToken));

    private static async Task<IResult> GetAsync(
        Guid id, TestRecordService service, CancellationToken cancellationToken) =>
        Map(await service.GetAsync(id, cancellationToken));

    // The single place that maps service results to HTTP.
    private static IResult Map(object result) => result switch
    {
        Created c => Results.Created($"/api/smoke/test-records/{c.Record.Id.Value}", ToResponse(c.Record)),
        InvalidText i => Results.Problem(
            title: "Invalid text", detail: i.Reason, statusCode: StatusCodes.Status400BadRequest),
        Found f => Results.Ok(ToResponse(f.Record)),
        NotFound => Results.NotFound(),
        _ => throw new UnreachableException(),
    };

    private static TestRecordResponse ToResponse(PersonalAIHub.Domain.TestRecords.TestRecord r) =>
        new(r.Id.Value, r.Text, r.CreatedAt);
}

public sealed record TestRecordRequest(string? Text);

public sealed record TestRecordResponse(Guid Id, string Text, DateTimeOffset CreatedAt);
