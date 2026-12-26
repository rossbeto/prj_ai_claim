using System.Text.Json.Serialization;
using ClaimsAssist.Api.Endpoints;
using ClaimsAssist.Api.Http;
using ClaimsAssist.Infrastructure;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

if (builder.Configuration["Logging:Format"] == "json")
{
    builder.Logging.ClearProviders().AddJsonConsole(o =>
    {
        o.UseUtcTimestamp = true;
        o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ ";
    });
}

builder.Services.AddOptions<UploadSettings>().Bind(builder.Configuration.GetSection("Uploads")).ValidateDataAnnotations().ValidateOnStart();
var uploads = builder.Configuration.GetSection("Uploads").Get<UploadSettings>() ?? new UploadSettings();
builder.WebHost.ConfigureKestrel(k =>
{
    k.AddServerHeader = false;
    k.Limits.MaxRequestBodySize = uploads.MaxRequestBytes;
});

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ProblemMapping>();
builder.Services.AddOpenApi();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapHealthEndpoints();
app.MapPolicyEndpoints();
app.MapClaimEndpoints();
app.MapSystemEndpoints();

app.Services.LogAiMode();
await app.Services.InitializeDatabaseAsync();
await app.RunAsync();

/// <summary>Entry point, visible to <c>WebApplicationFactory</c> in the tests.</summary>
public partial class Program;
