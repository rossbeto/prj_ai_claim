namespace ClaimsAssist.Application.Ports;

/// <summary>Wakes the processing worker after a submit, so it doesn't wait for its next poll (Phase 003).</summary>
public interface IWorkSignal
{
    void Notify();
}
