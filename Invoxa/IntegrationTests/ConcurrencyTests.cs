using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationTests;

// Uses the real database: needs Docker, user-secrets and applied migrations.
public class ConcurrencyTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task A_stale_writer_is_refused_and_cannot_overwrite_a_human_decision()
    {
        var id = Guid.NewGuid();
        try
        {
            await using (var seed = factory.Services.CreateAsyncScope())
            {
                var repo = seed.ServiceProvider.GetRequiredService<IDocumentRepository>();
                await repo.AddAsync(new Document(
                    id,
                    DocumentType.Invoice,
                    $"documents/{id}.png"),
                    CancellationToken.None);
                await repo.SaveChangesAsync(CancellationToken.None);
            }

            // a background job loads the document and holds on to its copy ...
            await using var jobScope = factory.Services.CreateAsyncScope();
            var jobRepo = jobScope.ServiceProvider.GetRequiredService<IDocumentRepository>();
            var stale = await jobRepo.GetForExtractionAsync(id, CancellationToken.None);

            // ... while a reviewer rejects the document in another request
            await using (var humanScope = factory.Services.CreateAsyncScope())
            {
                var humanRepo = humanScope.ServiceProvider.GetRequiredService<IDocumentRepository>();
                var current = await humanRepo.GetForExtractionAsync(id, CancellationToken.None);
                current!.Reject("wrong document");
                await humanRepo.SaveChangesAsync(CancellationToken.None);
            }

            // the job's late save must be refused
            stale!.StartExtraction();
            await Assert.ThrowsAsync<ConcurrentModificationException>(
                () => jobRepo.SaveChangesAsync(CancellationToken.None));

            // and the human's decision survived
            await using var checkScope = factory.Services.CreateAsyncScope();
            var fresh = await checkScope.ServiceProvider
                .GetRequiredService<IDocumentRepository>()
                .GetForExtractionAsync(id, CancellationToken.None);
            Assert.Equal(DocumentStatus.Rejected, fresh!.Status);
            Assert.Equal(ExtractionStatus.Queued, fresh.ExtractionStatus);   // the job's change never landed
        }
        finally
        {
            // leave no test row in the dev database
            await using var cleanup = factory.Services.CreateAsyncScope();
            var db = cleanup.ServiceProvider.GetRequiredService<InvoxaDbContext>();
            await db.Documents.Where(d => d.Id == id).ExecuteDeleteAsync();
        }
    }
}