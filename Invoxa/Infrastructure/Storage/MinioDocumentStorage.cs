using Application.Abstractions;
using Application.Exceptions;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;
using Minio.Exceptions;

namespace Infrastructure.Storage;

public sealed class MinioDocumentStorage
    (IMinioClient client, IOptions<MinioOptions> options)
    : IDocumentStorage
{
    private readonly string _bucket = options.Value.Bucket;
    
    public async Task<string> UploadAsync(
        Guid documentId,
        string extension,
        string contentType,
        Stream content,
        CancellationToken cancellationToken)
    {
        if (content.CanSeek)
            content.Position = 0;
        try
        {
            await EnsureBucketAsync(cancellationToken);

            var key = $"documents/{documentId}{extension}";
            await client.PutObjectAsync(new PutObjectArgs()
                .WithBucket(_bucket)
                .WithObject(key)
                .WithStreamData(content)
                .WithObjectSize(content.Length)
                .WithContentType(contentType), cancellationToken);
            return key;
        }

        catch (Exception ex) when (ex is MinioException or HttpRequestException)
        {
            throw new StorageException($"Could not write document '{documentId}' to storage.", ex);
        }
    }
    
    private async Task EnsureBucketAsync(CancellationToken cancellationToken)
    {
        var exists = await client.BucketExistsAsync(new BucketExistsArgs()
            .WithBucket(_bucket), cancellationToken);
        if (!exists)
            await client.MakeBucketAsync(new MakeBucketArgs()
                .WithBucket(_bucket), cancellationToken);
    }
    
    public async Task<byte[]> DownloadAsync(string fileKey, CancellationToken ct)
    {
        try
        {
            using var ms = new MemoryStream();
            await client.GetObjectAsync(new GetObjectArgs()
                .WithBucket(_bucket).WithObject(fileKey)
                .WithCallbackStream((stream, token) => stream.CopyToAsync(ms, token)), ct);
            return ms.ToArray();
        }
        catch (Exception ex) when (ex is MinioException or HttpRequestException)
        {
            throw new StorageException($"Could not read '{fileKey}' from storage.", ex);
        }
    }
}