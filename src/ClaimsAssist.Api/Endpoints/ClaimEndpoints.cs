using ClaimsAssist.Api.Http;
using ClaimsAssist.Application.Claims;
using ClaimsAssist.Domain.Claims;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace ClaimsAssist.Api.Endpoints;

public sealed record ReviewRequest(ReviewDecision Decision, string? Adjuster, string? Note, ReviewFields? Fields);

public sealed record ReprocessRequest(string? Actor);

public static class ClaimEndpoints
{
    public static IEndpointRouteBuilder MapClaimEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/claims").WithTags("Claims");

        group.MapPost("/", SubmitAsync)
            .WithSummary("First notice of loss: policy number, narrative and up to 5 documents (multipart)")
            .Accepts<IFormFile>("multipart/form-data")
            .DisableAntiforgery()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/", ListAsync).WithSummary("Claims, newest first, optionally filtered by status (comma-separated or repeated)");

        group.MapGet("/{id:guid}", async (Guid id, GetClaim get, HttpContext http, CancellationToken ct) =>
        {
            var claim = await get.HandleAsync(id, ct);
            http.Response.Headers.ETag = ETag(claim.Version);
            return TypedResults.Ok(claim);
        }).WithSummary("One claim with its policy, documents, AI suggestion, triage and history")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/documents/{documentId}", async (Guid id, string documentId, GetDocument get, HttpContext http, CancellationToken ct) =>
        {
            var doc = await get.HandleAsync(id, documentId, ct);
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return TypedResults.File(doc.Content, doc.Meta.ContentType, doc.Meta.FileName);
        }).WithSummary("Download an uploaded document")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{id:guid}/review", ReviewAsync)
            .WithSummary("The adjuster's decision; send If-Match with the ETag of the claim you reviewed")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/{id:guid}/reprocess", async (Guid id, ReprocessRequest? body, ReprocessClaim reprocess, GetClaim get, HttpContext http, CancellationToken ct) =>
        {
            await reprocess.HandleAsync(id, body?.Actor, ct);
            var claim = await get.HandleAsync(id, ct);
            http.Response.Headers.ETag = ETag(claim.Version);
            return TypedResults.Accepted($"/api/claims/{id}", claim);
        }).WithSummary("Run the AI again (from ExtractionFailed, FastTrack, NeedsReview or InfoRequested)")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }

    public static string ETag(uint version) => $"\"{version}\"";

    /// <summary>Accepts <c>"123"</c> and the weak form <c>W/"123"</c>.</summary>
    public static bool TryParseETag(string? value, out uint version)
    {
        version = 0;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }
        var v = value.Trim();
        if (v.StartsWith("W/", StringComparison.Ordinal))
        {
            v = v[2..];
        }
        return v.Length > 2 && v[0] == '"' && v[^1] == '"'
            && uint.TryParse(v[1..^1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out version);
    }

    private static async Task<Results<Ok<ClaimDetailDto>, ProblemHttpResult>> ReviewAsync(
        Guid id, ReviewRequest body, HttpContext http, ReviewClaim review, GetClaim get, CancellationToken ct)
    {
        if (!TryParseETag(http.Request.Headers.IfMatch.ToString(), out var version))
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status412PreconditionFailed, title: "If-Match required",
                detail: "send If-Match with the ETag from GET /api/claims/{id}, so a decision never applies to a claim that changed meanwhile");
        }
        await review.HandleAsync(new ReviewClaimCommand(id, version, body.Decision, body.Adjuster ?? string.Empty, body.Note, body.Fields), ct);
        var claim = await get.HandleAsync(id, ct);
        http.Response.Headers.ETag = ETag(claim.Version);
        return TypedResults.Ok(claim);
    }

    private static async Task<Results<Accepted<SubmitClaimResult>, ProblemHttpResult>> SubmitAsync(
        HttpRequest request, SubmitClaim submit, IOptions<UploadSettings> uploadOptions, CancellationToken ct)
    {
        var settings = uploadOptions.Value;
        if (!request.HasFormContentType)
        {
            throw new UploadRejectedException(StatusCodes.Status415UnsupportedMediaType, "send the claim as multipart/form-data");
        }
        if (request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
        {
            size.MaxRequestBodySize = settings.MaxRequestBytes;
        }
        request.HttpContext.Features.Set<IFormFeature>(new FormFeature(request, new FormOptions
        {
            MultipartBodyLengthLimit = settings.MaxRequestBytes,
            ValueLengthLimit = 64 * 1024,
        }));

        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(ct);
        }
        catch (InvalidDataException)
        {
            throw new UploadRejectedException(StatusCodes.Status413PayloadTooLarge, $"the request is larger than {settings.MaxRequestBytes} bytes");
        }

        var errors = new Dictionary<string, string[]>();
        var policyNumber = form["policyNumber"].ToString();
        var narrative = form["narrative"].ToString();
        if (string.IsNullOrWhiteSpace(policyNumber))
        {
            errors["policyNumber"] = ["required"];
        }
        if (string.IsNullOrWhiteSpace(narrative))
        {
            errors["narrative"] = ["required"];
        }
        if (form.Files.Count > settings.MaxFiles)
        {
            errors["files"] = [$"at most {settings.MaxFiles} files"];
        }
        if (errors.Count > 0)
        {
            return TypedResults.Problem(new HttpValidationProblemDetails(errors) { Status = StatusCodes.Status400BadRequest, Title = "Invalid claim" });
        }

        var files = new List<UploadedFile>(form.Files.Count);
        foreach (var file in form.Files)
        {
            files.Add(await UploadValidator.ReadAsync(file, settings, ct));
        }
        var result = await submit.HandleAsync(new SubmitClaimCommand(policyNumber, narrative, files), ct);
        return TypedResults.Accepted($"/api/claims/{result.Id}", result);
    }

    private static async Task<Results<Ok<PagedResult<ClaimSummaryDto>>, ValidationProblem>> ListAsync(
        string[]? status, int? page, int? pageSize, ListClaims list, CancellationToken ct)
    {
        var statuses = new List<ClaimStatus>();
        foreach (var value in (status ?? []).SelectMany(s => s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
        {
            if (!Enum.TryParse<ClaimStatus>(value, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["status"] = [$"unknown status '{value}'; one of {string.Join(", ", Enum.GetNames<ClaimStatus>())}"],
                });
            }
            statuses.Add(parsed);
        }
        var query = new ClaimQuery(statuses.Count > 0 ? statuses : null, page ?? 1, pageSize ?? 20);
        return TypedResults.Ok(await list.HandleAsync(query, ct));
    }
}
