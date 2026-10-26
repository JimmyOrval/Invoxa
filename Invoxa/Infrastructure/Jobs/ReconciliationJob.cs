using System.Linq.Expressions;
using Application.Abstractions;
using Application.Features.Reconciliation.Commands.RunReconciliation;
using Hangfire;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Jobs;

public sealed class HangfireReconciliationJobScheduler(
    IBackgroundJobClient jobs, ILogger<HangfireReconciliationJobScheduler> logger) : IReconciliationJobScheduler
{
    public void Enqueue()
    {
        try
        {
            jobs.Enqueue((Expression<Func<IReconciliationJob, Task>>)
                (job => job.RunAsync(CancellationToken.None)));
        }
        catch (Exception ex)
        {
            // Best effort by contract: the caller's change is already committed, so a failure here must not turn a
            // successful Verify into an error. The admin "run reconciliation" endpoint is the recovery.
            logger.LogError(ex, "Could not enqueue the reconciliation job.");
        }
    }
}

public interface IReconciliationJob
{
    // the attribute must sit on the interface method because we enqueue via the interface
    [AutomaticRetry(Attempts = 3, DelaysInSeconds = [30, 120, 300])]
    Task RunAsync(CancellationToken ct);
}

public sealed class ReconciliationJob(ISender sender) : IReconciliationJob
{
    public Task RunAsync(CancellationToken ct) => sender.Send(new RunReconciliationCommand(), ct);
}