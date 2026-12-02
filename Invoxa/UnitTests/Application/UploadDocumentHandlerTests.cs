using Application.Abstractions;
using Application.Features.Documents.Commands.UploadDocument;
using Domain.Entities;
using Domain.Enums;

namespace UnitTests.Application;

public class UploadDocumentHandlerTests
{
    private sealed class Fakes
    {
        public readonly List<string> Calls = [];
        public bool FailSave;
        public Document? Saved;

        public IDocumentStorage Storage => new FakeStorage(this);
        public IDocumentRepository Repo => new FakeRepo(this);
        public IExtractionJobScheduler Scheduler => new FakeScheduler(this);

        private sealed class FakeStorage(Fakes f) : IDocumentStorage
        {
            public Task<string> UploadAsync(Guid id, string ext, string ct, Stream s, CancellationToken t)
            { f.Calls.Add("store"); return Task.FromResult($"documents/{id}{ext}"); }
            
            public Task<byte[]> DownloadAsync(
                string fileKey,
                CancellationToken ct)
            {
                return Task.FromResult(Array.Empty<byte>());
            }
        }
        private sealed class FakeRepo(Fakes f) : IDocumentRepository
        {
            public Task AddAsync(Document d, CancellationToken t) { f.Saved = d; return Task.CompletedTask; }
            public Task SaveChangesAsync(CancellationToken t)
            {
                f.Calls.Add("save");
                return f.FailSave ? throw new InvalidOperationException("db down") : Task.CompletedTask;
            }
            public Task<Document?> GetTrackedAsync(
                Guid id,
                CancellationToken t)
            {
                return Task.FromResult<Document?>(null);
            }
            
            public void RequireVersion(Document document, uint expectedVersion)
            {
                // No-op for this fake.
            }
        }
        private sealed class FakeScheduler(Fakes f) : IExtractionJobScheduler
        {
            public void Enqueue(Guid id) => f.Calls.Add("enqueue");
        }
    }

    private static UploadDocumentCommand Cmd()
        => new(new MemoryStream([1]), "inv.pdf", "application/pdf", 1, DocumentType.Invoice);

    [Fact]
    public async Task Stores_then_saves_then_enqueues_a_Pending_Queued_document()
    {
        var f = new Fakes();
        var handler = new UploadDocumentCommandHandler(f.Storage, f.Repo, f.Scheduler);

        var result = await handler.Handle(Cmd(), default);

        Assert.Equal(["store", "save", "enqueue"], f.Calls);
        Assert.Equal(result.DocumentId, f.Saved!.Id);
        Assert.Equal(DocumentStatus.Pending, f.Saved.Status);
        Assert.Equal(ExtractionStatus.Queued, f.Saved.ExtractionStatus);
        Assert.Equal($"documents/{result.DocumentId}.pdf", f.Saved.FileKey);
    }

    [Fact]
    public async Task Never_enqueues_when_the_save_fails()
    {
        var f = new Fakes { FailSave = true };
        var handler = new UploadDocumentCommandHandler(f.Storage, f.Repo, f.Scheduler);

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(Cmd(), default));

        Assert.DoesNotContain("enqueue", f.Calls);
    }
}