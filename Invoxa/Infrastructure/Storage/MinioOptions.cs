namespace Infrastructure.Storage;

public sealed class MinioOptions
{
    public const string SectionName = "Minio";
    public string Endpoint { get; init; } = "localhost:9000";
    public string AccessKey { get; init; } = "";
    public string SecretKey { get; init; } = "";
    public string Bucket { get; init; } = "documents";
    public bool UseSsl { get; init; }
}