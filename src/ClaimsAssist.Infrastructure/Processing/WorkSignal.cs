using ClaimsAssist.Application.Ports;

namespace ClaimsAssist.Infrastructure.Processing;

/// <summary>Wakes the worker after a submit or reprocess; many notifications while it is busy collapse into one.</summary>
internal sealed class WorkSignal : IWorkSignal, IDisposable
{
    private readonly SemaphoreSlim _signal = new(0, 1);

    public void Notify()
    {
        try
        {
            _signal.Release();
        }
        catch (SemaphoreFullException)
        {
            // already signalled
        }
    }

    /// <summary>True when notified, false after <paramref name="timeout"/>.</summary>
    public Task<bool> WaitAsync(TimeSpan timeout, CancellationToken ct) => _signal.WaitAsync(timeout, ct);

    public void Dispose() => _signal.Dispose();
}
