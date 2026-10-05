using Application.Abstractions;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;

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
    
    private async Task EnsureBucketAsync(CancellationToken cancellationToken)
    {
        var exists = await client.BucketExistsAsync(new BucketExistsArgs()
            .WithBucket(_bucket), cancellationToken);
        if (!exists)
            await client.MakeBucketAsync(new MakeBucketArgs()
                .WithBucket(_bucket), cancellationToken);
    }
}