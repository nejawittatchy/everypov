namespace EveryPOV.Application.Abstractions;

public sealed record StorageObjectMetadata(
    string Key,
    long SizeBytes,
    string ContentType,
    DateTimeOffset? LastModified
);

/// <summary>
/// S3-compatible object storage abstraction used for fast WebP gallery thumbnails
/// (Cloudflare R2 in production, MinIO locally, or local mock folder in early dev).
/// </summary>
public interface IFileStorageService
{
    Task<Uri> CreateUploadUrlAsync(string key, string contentType, TimeSpan expiry, CancellationToken ct = default);
    Task<Uri> CreateDownloadUrlAsync(string key, TimeSpan expiry, string? downloadFileName = null, CancellationToken ct = default);
    Task PutObjectAsync(string key, Stream content, string contentType, CancellationToken ct = default);
    Task<Stream> GetObjectAsync(string key, CancellationToken ct = default);
    Task DeleteAsync(string key, CancellationToken ct = default);
    Task<bool> ExistsAsync(string key, CancellationToken ct = default);
    Task<StorageObjectMetadata?> GetMetadataAsync(string key, CancellationToken ct = default);
}

public sealed record GoogleDriveTokenResult(
    string AccessToken,
    string? RefreshToken,
    DateTimeOffset ExpiresAt,
    string Email,
    string? SubjectId,
    string Scopes
);

public sealed record GoogleDriveResumableSession(
    Uri SessionUri,
    string ExpectedOrigin,
    DateTimeOffset ExpiresAt
);

public sealed record GoogleDriveFileMetadata(
    string FileId,
    string Name,
    string MimeType,
    long SizeBytes,
    IReadOnlyList<string> ParentFolderIds
);

/// <summary>
/// Organiser-connected Google Drive storage abstraction (least-privilege drive.file scope).
/// Guest browsers NEVER receive OAuth access tokens — only server-initiated resumable session URIs.
/// </summary>
public interface IGoogleDriveStorageService
{
    Uri BuildAuthorizationUrl(string state, string? loginHint = null);
    Task<GoogleDriveTokenResult> ExchangeCodeForTokensAsync(string code, CancellationToken ct = default);
    Task<string> RefreshAccessTokenAsync(string refreshToken, CancellationToken ct = default);
    Task<string> EnsureFolderAsync(string accessToken, string folderName, string? parentFolderId = null, CancellationToken ct = default);
    Task<GoogleDriveResumableSession> CreateResumableUploadSessionAsync(
        string accessToken,
        string eventFolderId,
        string fileName,
        string contentType,
        long fileSizeBytes,
        string originHeader,
        CancellationToken ct = default);
    Task<GoogleDriveFileMetadata?> GetFileMetadataAsync(string accessToken, string fileId, CancellationToken ct = default);
    Task<Stream> DownloadFileAsync(string accessToken, string fileId, CancellationToken ct = default);
    Task DeleteFileAsync(string accessToken, string fileId, CancellationToken ct = default);
    Task RevokeTokenAsync(string token, CancellationToken ct = default);
}

public sealed record PlanEntitlements(
    long MaxFileSizeBytes,
    int MaxPhotosPerBatch,
    int MaxConcurrentUploads,
    long MaxEventStorageBytes,
    string[] AllowedContentTypes
);

public interface IPlanEntitlementService
{
    Task<PlanEntitlements> GetEventEntitlementsAsync(Guid eventId, CancellationToken ct = default);
}

public interface ITokenProtector
{
    string Protect(string plaintext);
    string Unprotect(string protectedText);
}

public sealed record ImageValidationAndThumbnailResult(
    bool IsValid,
    string? FailureReason,
    string? DetectedMimeType,
    int Width,
    int Height,
    byte[]? ThumbnailWebpBytes
);

public interface IImageProcessingService
{
    Task<ImageValidationAndThumbnailResult> ValidateAndCreateThumbnailAsync(
        Stream originalStream,
        int maxThumbnailWidth,
        int quality,
        CancellationToken ct = default);
}

public interface IQrCodeService
{
    byte[] GeneratePng(string url, int pixelsPerModule = 10);
    string GenerateSvg(string url, int pixelsPerModule = 10);
}

public interface IEmailSender
{
    Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default);
}
