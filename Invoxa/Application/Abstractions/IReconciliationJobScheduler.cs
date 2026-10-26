namespace Application.Abstractions;

public interface IReconciliationJobScheduler
{
    // Best effort and never throws: it is called after the caller's change is committed, so a failure here
    // must not turn a successful action into an error. The admin "run reconciliation" endpoint is the recovery.
    void Enqueue();
}