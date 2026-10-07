using System.Linq.Expressions;
using Application.Features.Documents.Commands.ExtractDocument;
using Application.Abstractions;
using Hangfire;
using Hangfire.Server;
using MediatR;

namespace Infrastructure.Jobs;

public sealed class HangfireExtractionJobScheduler(IBackgroundJobClient jobs) : IExtractionJobScheduler
{
    // Phase 1 stub target: replaced by the real extraction job in the next step
    public void Enqueue(Guid documentId)
    {
        jobs.Enqueue((Expression<Func<IExtractionJob, Task>>)
            (job => job.RunAsync(
                documentId,
                null,
                CancellationToken.None)));
    }
}

public interface IExtractionJob
{
    // the attribute must sit on the interface method because we enqueue via the interface
    [AutomaticRetry(Attempts = ExtractionJob.MaxRetries, DelaysInSeconds = [30, 120, 300, 900])]
    Task RunAsync(Guid documentId, PerformContext? context, CancellationToken ct);
}

public sealed class ExtractionJob(ISender sender) : IExtractionJob
{
    public const int MaxRetries = 4;

    public Task RunAsync(Guid documentId, PerformContext? context, CancellationToken ct)
    {
        var retriesSoFar = context?.GetJobParameter<int>("RetryCount") ?? 0;
        var isFinalAttempt = retriesSoFar >= MaxRetries;
        return sender.Send(new ExtractDocumentCommand(documentId, IsFinalAttempt: isFinalAttempt), ct);
    }
}