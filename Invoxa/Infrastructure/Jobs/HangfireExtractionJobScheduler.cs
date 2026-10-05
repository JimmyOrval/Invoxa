using Application.Abstractions;
using Hangfire;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Jobs;

public class HangfireExtractionJobScheduler(IBackgroundJobClient jobs) : IExtractionJobScheduler
{
    public void Enqueue(Guid documentId)
    {
        jobs.Enqueue<IExtractionJob>(job => job.RunAsync(documentId, CancellationToken.None));
    }
}

public interface IExtractionJob
{
    Task RunAsync(Guid documentId, CancellationToken ct);
}

public sealed class LoggingExtractionJob(ILogger<LoggingExtractionJob> logger) : IExtractionJob
{
    public Task RunAsync(Guid documentId, CancellationToken ct)
    {
        logger.LogInformation("Extraction job received for document {DocumentId}", documentId);
        return Task.CompletedTask;
    }
}