using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;

namespace ClaimsAssist.IntegrationTests.Infra;

/// <summary>The synthetic claims in samples/ (copied to the test output).</summary>
public sealed record Sample(string Name, string Folder, JsonElement Expected)
{
    public static readonly string Root = Path.Combine(AppContext.BaseDirectory, "samples");

    public static IReadOnlyList<string> Names => [.. Directory.GetDirectories(Root).Select(d => Path.GetFileName(d)).Order(StringComparer.Ordinal)];

    public string PolicyNumber => Expected.GetProperty("policyNumber").GetString()!;

    public IReadOnlyList<string> Documents => [.. Expected.GetProperty("documents").EnumerateArray().Select(d => d.GetString()!)];

    public string Triage => Expected.GetProperty("triage").GetString()!;

    public IReadOnlyList<string> TriageReasons => [.. Expected.GetProperty("triageReasons").EnumerateArray().Select(r => r.GetString()!).Order(StringComparer.Ordinal)];

    public DateTimeOffset ReportedAt =>
        new(DateOnly.Parse(Expected.GetProperty("reportedOn").GetString()!, CultureInfo.InvariantCulture).ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero);

    public string Narrative => File.ReadAllText(Path.Combine(Folder, "narrative.txt")).Trim();

    public static Sample Load(string name)
    {
        var folder = Path.Combine(Root, name);
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "expected.json")));
        return new Sample(name, folder, doc.RootElement.Clone());
    }

    public MultipartFormDataContent Form()
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(PolicyNumber), "policyNumber" },
            { new StringContent(Narrative), "narrative" },
        };
        foreach (var name in Documents)
        {
            var file = new ByteArrayContent(File.ReadAllBytes(Path.Combine(Folder, name)));
            file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(file, "files", name);
        }
        return form;
    }
}

public static class Poll
{
    /// <summary>Polls until the condition holds (no fixed sleeps, rule 7); fails with the last value after the timeout.</summary>
    public static async Task<T> UntilAsync<T>(Func<Task<T>> read, Func<T, bool> done, TimeSpan timeout, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        var last = default(T);
        try
        {
            while (true)
            {
                last = await read();
                if (done(last))
                {
                    return last;
                }
                await Task.Delay(100, cts.Token);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            Assert.Fail($"condition not met within {timeout.TotalSeconds:0} s; last value: {last}");
            throw;
        }
    }
}
