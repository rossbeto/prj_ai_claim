using System.ClientModel;
using System.ClientModel.Primitives;
using System.Diagnostics;
using System.Text.Json;
using ClaimsAssist.Application.Ports;
using Microsoft.Extensions.AI;
using OpenAI;

namespace ClaimsAssist.Infrastructure.Ai;

/// <summary>Any OpenAI-compatible chat endpoint through Microsoft.Extensions.AI (<c>IChatClient</c>) with a JSON-schema response format.</summary>
internal sealed class OpenAiCompatibleLlmJsonClient : ILlmJsonClient
{
    private readonly IChatClient _chat;
    private readonly int _maxOutputTokens;
    private readonly Uri _endpoint;

    public OpenAiCompatibleLlmJsonClient(OpenAiOptions options, int maxOutputTokens, int timeoutSeconds)
    {
        ArgumentNullException.ThrowIfNull(options);
        _endpoint = new Uri(options.Endpoint);
        Model = options.Model;
        IsLocal = LocalUrlGuard.IsLocal(_endpoint);
        _maxOutputTokens = maxOutputTokens;
        var client = new OpenAIClient(
            new ApiKeyCredential(string.IsNullOrWhiteSpace(options.ApiKey) ? "local" : options.ApiKey),
            new OpenAIClientOptions { Endpoint = _endpoint, NetworkTimeout = TimeSpan.FromSeconds(timeoutSeconds), RetryPolicy = new ClientRetryPolicy(0) });
        _chat = client.GetChatClient(options.Model).AsIChatClient();
    }

    public string Provider => AiProviders.OpenAi;

    public string Model { get; }

    public bool IsLocal { get; }

    /// <summary>No cheap probe that works on every compatible server: the next real call decides.</summary>
    public Task<bool> IsReachableAsync(CancellationToken ct) => Task.FromResult(true);

    public async Task<LlmRawResult> CompleteJsonAsync(LlmRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var messages = new List<ChatMessage> { new(ChatRole.System, request.System) };
        messages.AddRange(request.Messages.Select(m => new ChatMessage(m.Role == LlmRole.User ? ChatRole.User : ChatRole.Assistant, m.Content)));
        var schema = JsonSerializer.Deserialize<JsonElement>(request.Schema.ToJsonString());
        var options = new ChatOptions
        {
            ResponseFormat = ChatResponseFormat.ForJsonSchema(schema, "claim_extraction"),
            Temperature = 0,
            MaxOutputTokens = _maxOutputTokens,
        };
        var start = Stopwatch.GetTimestamp();
        try
        {
            var response = await _chat.GetResponseAsync(messages, options, ct);
            return new LlmRawResult(
                response.Text,
                response.ModelId ?? Model,
                (int)(response.Usage?.InputTokenCount ?? 0),
                (int)(response.Usage?.OutputTokenCount ?? 0),
                Stopwatch.GetElapsedTime(start),
                Truncated: response.FinishReason == ChatFinishReason.Length);
        }
        catch (ClientResultException ex)
        {
            throw new LlmUnavailableException($"{_endpoint.Host} answered {ex.Status}: {ex.Message[..Math.Min(300, ex.Message.Length)]}", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new LlmUnavailableException($"cannot reach {_endpoint}: {ex.Message}", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new LlmUnavailableException($"{_endpoint.Host} did not answer in time", ex);
        }
    }
}
