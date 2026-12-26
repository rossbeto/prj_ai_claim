using ClaimsAssist.Application.System;

namespace ClaimsAssist.Api.Endpoints;

public static class SystemEndpoints
{
    public static IEndpointRouteBuilder MapSystemEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/system/info", (GetSystemInfo info) => TypedResults.Ok(info.Handle()))
            .WithTags("System")
            .WithSummary("Version, environment, the active AI provider/model/prompt and the triage thresholds");
        return app;
    }
}
