using ClaimsAssist.Application.Ports;
using ClaimsAssist.Application.Processing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ClaimsAssist.Infrastructure.Processing;

/// <summary>
/// The background loop (D-27): process claims while there are any, then wait for a signal or the poll interval.
/// When the model is unavailable it backs off exponentially (up to MaxBackoffSeconds). Exceptions never end the loop.
/// </summary>
internal sealed partial class ClaimProcessingWorker(
    IServiceScopeFactory scopes,
    WorkSignal signal,
    ILlmJsonClient llm,
    IOptions<ProcessingOptions> options,
    ILogger<ClaimProcessingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var o = options.Value;
        var poll = TimeSpan.FromSeconds(o.PollSeconds);
        var maxBackoff = TimeSpan.FromSeconds(o.MaxBackoffSeconds);
        var backoff = TimeSpan.Zero;
        LogStarted(logger, o.PollSeconds, o.LeaseSeconds, o.MaxAttempts);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // While backing off, probe the model first: leasing a claim per try would fill its audit timeline.
                if (backoff > TimeSpan.Zero && !await llm.IsReachableAsync(stoppingToken))
                {
                    backoff = Next(backoff, maxBackoff);
                    LogStillUnavailable(logger, llm.Provider, backoff.TotalSeconds);
                    await Task.Delay(backoff, stoppingToken);
                    continue;
                }
                ProcessOutcome outcome;
                await using (var scope = scopes.CreateAsyncScope())
                {
                    outcome = await scope.ServiceProvider.GetRequiredService<ProcessNextClaim>().HandleAsync(stoppingToken);
                }
                switch (outcome.Result)
                {
                    case ProcessResult.Idle:
                        backoff = TimeSpan.Zero;
                        await signal.WaitAsync(poll, stoppingToken);
                        break;
                    case ProcessResult.Unavailable:
                        backoff = Next(backoff, maxBackoff);
                        LogUnavailable(logger, outcome.ClaimNumber, outcome.Detail, backoff.TotalSeconds);
                        await Task.Delay(backoff, stoppingToken);
                        break;
                    default:
                        backoff = TimeSpan.Zero;
                        LogProcessed(logger, outcome.ClaimNumber, outcome.Result, outcome.Status, outcome.Detail);
                        break;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
#pragma warning disable CA1031 // the loop must survive anything; the claim keeps its lease and is retried after it expires
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogFailed(logger, ex);
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private static TimeSpan Next(TimeSpan backoff, TimeSpan max) =>
        backoff == TimeSpan.Zero ? TimeSpan.FromSeconds(Math.Min(2, max.TotalSeconds)) : TimeSpan.FromTicks(Math.Min(backoff.Ticks * 2, max.Ticks));

    [LoggerMessage(Level = LogLevel.Warning, Message = "AI ({Provider}) still unreachable; next check in {BackoffSeconds}s")]
    private static partial void LogStillUnavailable(ILogger logger, string provider, double backoffSeconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "Claim worker started: poll {PollSeconds}s, lease {LeaseSeconds}s, max attempts {MaxAttempts}")]
    private static partial void LogStarted(ILogger logger, int pollSeconds, int leaseSeconds, int maxAttempts);

    [LoggerMessage(Level = LogLevel.Information, Message = "Claim {ClaimNumber}: {Result} → {Status} ({Detail})")]
    private static partial void LogProcessed(ILogger logger, string? claimNumber, ProcessResult result, Domain.Claims.ClaimStatus? status, string? detail);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Claim {ClaimNumber} postponed, AI unavailable: {Detail}; next try in {BackoffSeconds}s")]
    private static partial void LogUnavailable(ILogger logger, string? claimNumber, string? detail, double backoffSeconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "Claim worker step failed; retrying in 5s")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
