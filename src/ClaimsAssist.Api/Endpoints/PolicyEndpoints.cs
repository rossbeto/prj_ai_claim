using ClaimsAssist.Application.Policies;

namespace ClaimsAssist.Api.Endpoints;

public static class PolicyEndpoints
{
    public static IEndpointRouteBuilder MapPolicyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/policies").WithTags("Policies");
        group.MapGet("/", async (string? search, FindPolicies find, CancellationToken ct) =>
            TypedResults.Ok(await find.HandleAsync(search, ct)))
            .WithSummary("Policies whose number or holder name starts with the search text (max 10)");
        group.MapGet("/{number}", async (string number, GetPolicy get, CancellationToken ct) =>
            TypedResults.Ok(await get.HandleAsync(number, ct)))
            .WithSummary("One policy by number")
            .ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}
