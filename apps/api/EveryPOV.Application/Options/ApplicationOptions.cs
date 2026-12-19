namespace EveryPOV.Application.Options;

public sealed class UploadLimitsOptions
{
    public const string SectionName = "UploadLimits";

    public long MaxFileSizeBytes { get; set; } = 20L * 1024 * 1024; // 20 MB
    public int MaxPhotosPerBatch { get; set; } = 10;
    public int MaxConcurrentUploadsPerClient { get; set; } = 3;
    public long DefaultMaxEventStorageBytes { get; set; } = 5L * 1024 * 1024 * 1024; // 5 GB default hypothesis
    public string[] AllowedContentTypes { get; set; } = ["image/jpeg", "image/png", "image/webp"];
    public int ThumbnailMaxWidthPx { get; set; } = 800;
    public int ThumbnailQuality { get; set; } = 80;
}

public sealed class ThumbnailStorageOptions
{
    public const string SectionName = "Storage:Thumbnails";

    public bool UseMock { get; set; } = true;
    public string Endpoint { get; set; } = "http://localhost:9000";
    public string BucketName { get; set; } = "everypov-thumbnails";
    public string AccessKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public bool ForcePathStyle { get; set; } = true;
    public string? PublicBaseUrl { get; set; }
    public string LocalMockPath { get; set; } = ".local-data/mock-thumbnails";
}

public sealed class GoogleDriveOptions
{
    public const string SectionName = "Storage:GoogleDrive";

    public bool UseMock { get; set; } = true;
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string RedirectUri { get; set; } = "http://localhost:5000/api/v1/integrations/google-drive/callback";
    public string[] Scopes { get; set; } =
    [
        "https://www.googleapis.com/auth/drive.file",
        "openid",
        "email"
    ];
    public string RootFolderName { get; set; } = "EveryPOV";
    public string[] AllowedUploadOrigins { get; set; } = ["http://localhost:3000"];
    public string LocalMockPath { get; set; } = ".local-data/mock-gdrive";
}

public sealed class AppOptions
{
    public const string SectionName = "App";

    public string WebBaseUrl { get; set; } = "http://localhost:3000";
    public string ApiBaseUrl { get; set; } = "http://localhost:5000";
    public int GuestSessionLifetimeHours { get; set; } = 72;
}
