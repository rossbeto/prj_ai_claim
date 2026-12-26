using ClaimsAssist.Application.Extraction;
using ClaimsAssist.Application.Ports;
using ClaimsAssist.Domain.Triage;

namespace ClaimsAssist.Application.System;

public sealed record AppInfo(string Version, string Environment, bool WorkerEnabled);

public sealed record AiInfo(string Provider, string Model, bool Local, string PromptVersion, string SchemaVersion);

public sealed record SystemInfoDto(string Version, string Environment, bool WorkerEnabled, AiInfo Ai, TriageSettings Triage);

/// <summary>Rule 6: the AI mode is always visible (provider "fake" included).</summary>
public sealed class GetSystemInfo(ILlmJsonClient llm, TriageSettings triage, AppInfo app)
{
    public SystemInfoDto Handle() =>
        new(app.Version, app.Environment, app.WorkerEnabled,
            new AiInfo(llm.Provider, llm.Model, llm.IsLocal, PromptCatalog.ExtractPromptVersion, ExtractionSchema.Version), triage);
}
