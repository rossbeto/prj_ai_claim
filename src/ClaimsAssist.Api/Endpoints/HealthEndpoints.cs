namespace ClaimsAssist.Api.Endpoints;

/// <summary>Ops endpoints. <c>/healthz</c> is liveness (no dependencies); <c>/readyz</c> gets real checks in Phase 002.</summary>
public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var version = app.ServiceProvider.GetRequiredService<IConfiguration>()["App:Version"] ?? "dev";
        app.MapGet("/healthz", () => TypedResults.Ok(new HealthResponse("ok", version)))
            .WithName("Liveness");
        app.MapGet("/readyz", () => TypedResults.Ok(new HealthResponse("ok", version)))
            .WithName("Readiness");
        return app;
    }
}

public sealed record HealthResponse(string Status, string Version);
