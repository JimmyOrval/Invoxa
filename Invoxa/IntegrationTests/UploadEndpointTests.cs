using System.Net;
using System.Net.Http.Json;
using Application.Abstractions;
using Domain.Entities;
using Microsoft.AspNetCore.Mvc.Testing;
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
        public Task<Document?> GetForExtractionAsync(
            Guid id,
            CancellationToken t)
            => Task.FromResult<Document?>(null);
        public Task<string?> GetFileKeyAsync(Guid id, CancellationToken ct) =>
            Task.FromResult<string?>(null);
    
        public Task<bool> HasPossibleDuplicateAsync(Guid id, CancellationToken ct) =>
            Task.FromResult(false);
    }
    private sealed class StubScheduler : IExtractionJobScheduler
    {
        public void Enqueue(Guid id) { }
    }
}