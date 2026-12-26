using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using ClaimsAssist.Application.Extraction;
using ClaimsAssist.Domain.Policies;
using ClaimsAssist.Infrastructure.Ai;
using ClaimsAssist.Infrastructure.Persistence;
using ClaimsAssist.Infrastructure.Text;
using ClaimsAssist.IntegrationTests.Infra;

namespace ClaimsAssist.IntegrationTests.LocalLlm;

/// <summary>
/// Opt-in (RUN_LOCAL_LLM=1, make test-local-llm): the real local model on every sample. Lenient by design (rule 7):
/// valid output, a plausible loss type, confidence in range, at least one quote found. Never asserts on free text.
/// </summary>
public class LocalLlmExtractionTests
{
    private static readonly string BaseUrl = Environment.GetEnvironmentVariable("OLLAMA_BASE_URL") ?? "http://127.0.0.1:11434";
    private static readonly string Model = Environment.GetEnvironmentVariable("LOCAL_LLM_MODEL") is { Length: > 0 } m ? m : "qwen3:4b";

    /// <summary>One line per sample (duration, tokens, extracted values); <c>make test-local-llm</c> prints it.</summary>
    public static readonly string ReportPath = Path.Combine(AppContext.BaseDirectory, "local-llm-report.txt");

    public static TheoryData<string> SampleNames() => [.. Sample.Names];

    private static async Task SkipUnlessReadyAsync()
    {
        if (Environment.GetEnvironmentVariable("RUN_LOCAL_LLM") != "1")
        {
            Assert.Skip("opt-in: RUN_LOCAL_LLM=1 (make test-local-llm)");
        }
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var tags = await http.GetFromJsonAsync<JsonElement>(new Uri($"{BaseUrl}/api/tags"), TestContext.Current.CancellationToken);
            if (!tags.GetProperty("models").EnumerateArray().Any(t => t.GetProperty("name").GetString() == Model))
            {
                Assert.Skip($"model {Model} is not pulled (ollama pull {Model})");
            }
        }
        catch (HttpRequestException ex)
        {
            Assert.Skip($"Ollama is not reachable at {BaseUrl}: {ex.Message}");
        }
    }

    [Theory(Timeout = 900_000)]   // qwen3:8b on CPU needs several minutes per sample
    [MemberData(nameof(SampleNames))]
    public async Task The_local_model_extracts_each_sample(string name)
    {
        await SkipUnlessReadyAsync();
        if (Environment.GetEnvironmentVariable("LOCAL_LLM_SAMPLE") is { Length: > 0 } only && only != name)
        {
            Assert.Skip($"LOCAL_LLM_SAMPLE={only}");
        }
        var sample = Sample.Load(name);
        var policy = DemoSeeder.All.Single(p => p.Number == sample.PolicyNumber);
        var pdfs = new PdfPigTextExtractor();
        var docs = sample.Documents
            .Select(d => new SourceDocument(d, pdfs.Extract(d, "application/pdf", File.ReadAllBytes(Path.Combine(sample.Folder, d))).Text)).ToList();
        using var http = new HttpClient { BaseAddress = new Uri(BaseUrl.TrimEnd('/') + "/"), Timeout = TimeSpan.FromMinutes(5) };
        var llm = new OllamaLlmJsonClient(http, new OllamaOptions { BaseUrl = BaseUrl, Model = Model }, maxOutputTokens: 1500);
        var extractor = new ClaimExtractor(llm, new PromptCatalog(), new ExtractorSettings(), TimeProvider.System);

        var watch = Stopwatch.StartNew();
        var outcome = await extractor.ExtractAsync(new ExtractionInput(policy.Product, policy.Period, sample.Narrative, docs), TestContext.Current.CancellationToken);
        watch.Stop();

        var s = outcome.Suggestion;
        var line =
            $"{name} {Model}: {watch.Elapsed.TotalSeconds:0.0}s, calls {outcome.Attempts.Count}, tokens in/out " +
            $"{outcome.Attempts.Sum(a => a.Raw?.InputTokens ?? 0)}/{outcome.Attempts.Sum(a => a.Raw?.OutputTokens ?? 0)}, " +
            $"lossType {s?.LossType}, amount {s?.EstimatedAmount}, date {s?.IncidentDate}, injuries {s?.InjuriesReported}, " +
            $"confidence {s?.Confidence:0.00}, evidence misses [{string.Join(",", outcome.EvidenceMisses)}]" +
            string.Concat(outcome.Attempts.Where(a => a.Errors.Count > 0).Select(a => $"; call {a.Call} errors: {string.Join(" | ", a.Errors)}"));
        TestContext.Current.TestOutputHelper?.WriteLine(line);
        await File.AppendAllTextAsync(ReportPath, line + Environment.NewLine, TestContext.Current.CancellationToken);
        Assert.NotNull(s);
        var expected = Enum.Parse<LossType>(sample.Expected.GetProperty("lossType").GetString()!);
        Assert.Contains(s.LossType, new[] { expected, LossType.Other });
        Assert.InRange(s.Confidence, 0, 1);
        Assert.True(s.Evidence.Count > outcome.EvidenceMisses.Count, "at least one quote should be found in the sources");
    }
}
