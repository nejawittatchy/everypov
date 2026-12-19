using Amazon.S3;
using Amazon.S3.Model;
using EveryPOV.Application.Abstractions;
using EveryPOV.Application.Options;
using Microsoft.Extensions.Options;

namespace EveryPOV.Infrastructure.Storage;

/// <summary>
/// S3-compatible thumbnail storage (Cloudflare R2 in production, MinIO locally).
/// Only stores lightweight WebP gallery thumbnails — original photos live in the organiser's Google Drive.
/// </summary>
public sealed class S3CompatibleStorageService(
    IAmazonS3 s3Client,
    IOptions<ThumbnailStorageOptions> options) : IFileStorageService
{
    private readonly ThumbnailStorageOptions _options = options.Value;

    public Task<Uri> CreateUploadUrlAsync(string key, string contentType, TimeSpan expiry, CancellationToken ct = default)
    {
        var req = new GetPreSignedUrlRequest
        {
            BucketName = _options.BucketName,
            Key = key,
            Verb = HttpVerb.PUT,
            ContentType = contentType,
            Expires = DateTime.UtcNow.Add(expiry)
        };
        return Task.FromResult(new Uri(s3Client.GetPreSignedURL(req)));
    }

    public Task<Uri> CreateDownloadUrlAsync(string key, TimeSpan expiry, string? downloadFileName = null, CancellationToken ct = default)
    {
        var req = new GetPreSignedUrlRequest
        {
            BucketName = _options.BucketName,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.Add(expiry)
        };

        if (!string.IsNullOrWhiteSpace(downloadFileName))
        {
            req.ResponseHeaderOverrides.ContentDisposition = $"attachment; filename=\"{downloadFileName.Replace("\"", string.Empty)}\"";
        }

        return Task.FromResult(new Uri(s3Client.GetPreSignedURL(req)));
    }

    public async Task PutObjectAsync(string key, Stream content, string contentType, CancellationToken ct = default)
    {
        var req = new PutObjectRequest
        {
            BucketName = _options.BucketName,
            Key = key,
            InputStream = content,
            ContentType = contentType,
            DisablePayloadSigning = true
        };
        await s3Client.PutObjectAsync(req, ct);
    }

    public async Task<Stream> GetObjectAsync(string key, CancellationToken ct = default)
    {
        var response = await s3Client.GetObjectAsync(_options.BucketName, key, ct);
        return response.ResponseStream;
    }

    public Task DeleteAsync(string key, CancellationToken ct = default) =>
        s3Client.DeleteObjectAsync(_options.BucketName, key, ct);

    public async Task<bool> ExistsAsync(string key, CancellationToken ct = default)
    {
        try
        {
            await s3Client.GetObjectMetadataAsync(_options.BucketName, key, ct);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public async Task<StorageObjectMetadata?> GetMetadataAsync(string key, CancellationToken ct = default)
    {
        try
        {
            var meta = await s3Client.GetObjectMetadataAsync(_options.BucketName, key, ct);
            return new StorageObjectMetadata(
                key,
                meta.ContentLength,
                meta.Headers.ContentType,
                new DateTimeOffset(DateTime.SpecifyKind(meta.LastModified, DateTimeKind.Utc)));
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }
}

public sealed class LocalMockFileStorageService(
    IOptions<ThumbnailStorageOptions> options,
    IOptions<AppOptions> appOptions) : IFileStorageService
{
    private readonly string _rootPath = Path.GetFullPath(options.Value.LocalMockPath);
    private readonly string _apiBaseUrl = appOptions.Value.ApiBaseUrl.TrimEnd('/');

    public Task<Uri> CreateUploadUrlAsync(string key, string contentType, TimeSpan expiry, CancellationToken ct = default) =>
        Task.FromResult(new Uri($"{_apiBaseUrl}/api/v1/dev/mock-thumbnails/{Uri.EscapeDataString(key)}"));

    public Task<Uri> CreateDownloadUrlAsync(string key, TimeSpan expiry, string? downloadFileName = null, CancellationToken ct = default) =>
        Task.FromResult(new Uri($"{_apiBaseUrl}/api/v1/dev/mock-thumbnails/{Uri.EscapeDataString(key)}"));

    public async Task PutObjectAsync(string key, Stream content, string contentType, CancellationToken ct = default)
    {
        var fullPath = ResolvePath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await using var fs = File.Create(fullPath);
        await content.CopyToAsync(fs, ct);
    }

    public Task<Stream> GetObjectAsync(string key, CancellationToken ct = default)
    {
        Stream stream = File.OpenRead(ResolvePath(key));
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string key, CancellationToken ct = default)
    {
        var fullPath = ResolvePath(key);
        if (File.Exists(fullPath)) File.Delete(fullPath);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(string key, CancellationToken ct = default) =>
        Task.FromResult(File.Exists(ResolvePath(key)));

    public Task<StorageObjectMetadata?> GetMetadataAsync(string key, CancellationToken ct = default)
    {
        var fullPath = ResolvePath(key);
        if (!File.Exists(fullPath)) return Task.FromResult<StorageObjectMetadata?>(null);
        var info = new FileInfo(fullPath);
        return Task.FromResult<StorageObjectMetadata?>(new StorageObjectMetadata(
            key, info.Length, "image/webp", new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero)));
    }

    private string ResolvePath(string key)
    {
        var normalized = key.Replace('\\', '/').TrimStart('/');
        var fullPath = Path.GetFullPath(Path.Combine(_rootPath, normalized));
        if (!fullPath.StartsWith(_rootPath, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Invalid storage key path.");
        }
        return fullPath;
    }
}
