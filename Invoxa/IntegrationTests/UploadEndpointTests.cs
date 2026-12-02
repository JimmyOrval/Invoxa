using System.Net;
using System.Net.Http.Json;
using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace IntegrationTests;

public class UploadEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
    {
        // keep the real pipeline (controller, MediatR, validators, exception handler); fake only I/O
        Replace<IDocumentStorage>(s, new StubStorage());
        Replace<IDocumentRepository>(s, new StubRepo());
        Replace<IExtractionJobScheduler>(s, new StubScheduler());
        s.AddAuthentication(TestAuthHandler.Scheme)
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.Scheme, _ => { });
    })).CreateClient();

    private static void Replace<T>(IServiceCollection s, T impl) where T : class
    {
        s.RemoveAll<T>();
        s.AddSingleton(impl);
    }

    private static MultipartFormDataContent Form(byte[] bytes, string name)
        => new()
        {
            { new ByteArrayContent(bytes), "file", name },
            { new StringContent("Invoice"), "type" }
        };

    [Fact]
    public async Task Real_png_is_accepted_with_202()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0];
        var response = await _client.PostAsync("/api/documents", Form(png, "scan.png"));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [Theory]
    [InlineData("notes.txt")]
    [InlineData("fake.png")]
    public async Task Text_content_is_rejected_with_400_and_our_error_shape(string name)
    {
        var response = await _client.PostAsync("/api/documents", Form("hello"u8.ToArray(), name));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Presentation.Errors.ErrorResponse>();
        Assert.Equal("VALIDATION_ERROR", body!.ErrorCode);
    }
    
        [Fact]
    public async Task A_screen_older_than_the_stored_document_is_refused()
    {
        var id = Guid.NewGuid();
        try
        {
            await using (var seed = factory.Services.CreateAsyncScope())
            {
                var repo = seed.ServiceProvider.GetRequiredService<IDocumentRepository>();
                await repo.AddAsync(
                    new Document(id, DocumentType.Invoice, $"documents/{id}.png"),
                    CancellationToken.None);
                await repo.SaveChangesAsync(CancellationToken.None);
            }

            // reviewer B opens the document: the screen carries this version
            uint seenByB;
            await using (var readScope = factory.Services.CreateAsyncScope())
            {
                var dto = await readScope.ServiceProvider.GetRequiredService<IDocumentQueries>()
                    .GetByIdAsync(id, CancellationToken.None);
                seenByB = dto!.Version;
            }

            // reviewer A changes the document in the meantime
            await using (var changeScope = factory.Services.CreateAsyncScope())
            {
                var repo = changeScope.ServiceProvider.GetRequiredService<IDocumentRepository>();
                var doc = await repo.GetTrackedAsync(id, CancellationToken.None);
                doc!.StartExtraction();
                await repo.SaveChangesAsync(CancellationToken.None);
            }

            // B's save arrives later with the version B saw: refused ...
            await using var saveScope = factory.Services.CreateAsyncScope();
            var saveRepo = saveScope.ServiceProvider.GetRequiredService<IDocumentRepository>();
            var tracked = await saveRepo.GetTrackedAsync(id, CancellationToken.None);
            Assert.Throws<ConcurrentModificationException>(
                () => saveRepo.RequireVersion(tracked!, seenByB));

            // ... while the version a fresh screen carries is accepted
            var fresh = await saveScope.ServiceProvider.GetRequiredService<IDocumentQueries>()
                .GetByIdAsync(id, CancellationToken.None);
            Assert.NotEqual(seenByB, fresh!.Version);
            saveRepo.RequireVersion(tracked!, fresh.Version);
        }
        finally
        {
            await using var cleanup = factory.Services.CreateAsyncScope();
            var db = cleanup.ServiceProvider.GetRequiredService<InvoxaDbContext>();
            await db.Documents.Where(d => d.Id == id).ExecuteDeleteAsync();
        }
    }

    private sealed class StubStorage : IDocumentStorage
    {
        public Task<string> UploadAsync(Guid id, string ext, string ct, Stream s, CancellationToken t)
            => Task.FromResult($"documents/{id}{ext}");
        
        public Task<byte[]> DownloadAsync(
            string fileKey,
            CancellationToken ct)
            => Task.FromResult(Array.Empty<byte>());
    }
    private sealed class StubRepo : IDocumentRepository
    {
        public Task AddAsync(Document d, CancellationToken t) => Task.CompletedTask;
        public Task SaveChangesAsync(CancellationToken t) => Task.CompletedTask;
        public Task<Document?> GetTrackedAsync(
            Guid id,
            CancellationToken t)
            => Task.FromResult<Document?>(null);
        public void RequireVersion(Document document, uint expectedVersion)
        {
            // No-op for this stub.
        }
    }
    private sealed class StubScheduler : IExtractionJobScheduler
    {
        public void Enqueue(Guid id) { }
    }
}