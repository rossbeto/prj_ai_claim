using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ClaimsAssist.Application.Ports;

namespace ClaimsAssist.Infrastructure.Ai;

/// <summary>
/// Ollama's native <c>/api/chat</c> over plain HTTP: <c>format</c> = the JSON schema (constrained decoding),
/// <c>think</c>, <c>keep_alive</c>, <c>temperature 0</c>, <c>num_predict</c>. No retry handler: the worker owns retries.
/// </summary>
internal sealed class OllamaLlmJsonClient(HttpClient http, OllamaOptions options, int maxOutputTokens) : ILlmJsonClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public string Provider => AiProviders.Ollama;

    public string Model => options.Model;

    public bool IsLocal => true;   // enforced by AiOptionsValidator

    public async Task<bool> IsReachableAsync(CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(5));
            using var response = await http.GetAsync("api/tags", cts.Token);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return false;
        }
    }

    public async Task<LlmRawResult> CompleteJsonAsync(LlmRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var messages = new JsonArray { new JsonObject { ["role"] = "system", ["content"] = request.System } };
        foreach (var m in request.Messages)
        {
            messages.Add(new JsonObject { ["role"] = m.Role == LlmRole.User ? "user" : "assistant", ["content"] = m.Content });
        }
        var body = new JsonObject
        {
            ["model"] = options.Model,
            ["messages"] = messages,
            ["stream"] = false,
            ["format"] = request.Schema.DeepClone(),
            ["think"] = options.Think,
            ["keep_alive"] = options.KeepAlive,
            ["options"] = new JsonObject { ["temperature"] = 0, ["num_predict"] = maxOutputTokens },
        };

        var start = Stopwatch.GetTimestamp();
        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync("api/chat", body, Json, ct);
        }
        catch (HttpRequestException ex) when (ex.InnerException is SocketException || ex.HttpRequestError == HttpRequestError.ConnectionError)
        {
            throw new LlmUnavailableException(
                $"cannot reach Ollama at {http.BaseAddress}; is it running? (containers need OLLAMA_HOST=0.0.0.0)", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new LlmUnavailableException($"Ollama request failed: {ex.Message}", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new LlmUnavailableException($"Ollama did not answer within {http.Timeout.TotalSeconds:0} s", ex);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new LlmUnavailableException($"model {options.Model} is not available in Ollama; run: ollama pull {options.Model}");
            }
            if (!response.IsSuccessStatusCode)
            {
                var text = await response.Content.ReadAsStringAsync(ct);
                throw new LlmUnavailableException($"Ollama answered {(int)response.StatusCode}: {text[..Math.Min(300, text.Length)]}");
            }
            var answer = await response.Content.ReadFromJsonAsync<ChatResponse>(Json, ct)
                ?? throw new LlmUnavailableException("Ollama returned an empty response");
            return new LlmRawResult(
                answer.Message?.Content ?? string.Empty,
                answer.Model ?? options.Model,
                answer.PromptEvalCount,
                answer.EvalCount,
                Stopwatch.GetElapsedTime(start),
                Truncated: answer.DoneReason == "length");
        }
    }

    private sealed record ChatResponse(
        string? Model,
        ChatMessage? Message,
        [property: JsonPropertyName("done_reason")] string? DoneReason,
        [property: JsonPropertyName("prompt_eval_count")] int PromptEvalCount,
        [property: JsonPropertyName("eval_count")] int EvalCount);

    private sealed record ChatMessage(string? Role, string? Content);
}
