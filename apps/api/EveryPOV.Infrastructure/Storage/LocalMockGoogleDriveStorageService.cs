using System.Text.Json;
using EveryPOV.Application.Abstractions;
using EveryPOV.Application.Options;
using Microsoft.Extensions.Options;

namespace EveryPOV.Infrastructure.Storage;

/// <summary>
/// Local filesystem mock for Google Drive during development prior to configuring
/// Google Cloud OAuth credentials. Stores simulated Drive files under .local-data/mock-gdrive.
/// </summary>
public sealed class LocalMockGoogleDriveStorageService(
    IOptions<GoogleDriveOptions> driveOptions,
    IOptions<AppOptions> appOptions) : IGoogleDriveStorageService
{
    private readonly string _rootPath = Path.GetFullPath(driveOptions.Value.LocalMockPath);
    private readonly string _apiBaseUrl = appOptions.Value.ApiBaseUrl.TrimEnd('/');

    public Uri BuildAuthorizationUrl(string state, string? loginHint = null)
    {
        var email = Uri.EscapeDataString(string.IsNullOrWhiteSpace(loginHint) ? "mock-organiser@everypov.local" : loginHint);
        return new Uri($"{_apiBaseUrl}/api/v1/integrations/google-drive/callback?code=mock-{email}&state={Uri.EscapeDataString(state)}");
    }

    public Task<GoogleDriveTokenResult> ExchangeCodeForTokensAsync(string code, CancellationToken ct = default)
    {
        var email = code.StartsWith("mock-", StringComparison.Ordinal)
            ? Uri.UnescapeDataString(code["mock-".Length..])
            : "mock-organiser@everypov.local";

        return Task.FromResult(new GoogleDriveTokenResult(
            AccessToken: $"mock-access-{Guid.NewGuid():N}",
            RefreshToken: $"mock-refresh-{Guid.NewGuid():N}",
            ExpiresAt: DateTimeOffset.UtcNow.AddHours(1),
            Email: email,
            SubjectId: $"mock-sub-{email.ToLowerInvariant()}",
            Scopes: "https://www.googleapis.com/auth/drive.file openid email"));
    }

    public Task<string> RefreshAccessTokenAsync(string refreshToken, CancellationToken ct = default) =>
        Task.FromResult($"mock-access-{Guid.NewGuid():N}");

    public Task<string> EnsureFolderAsync(string accessToken, string folderName, string? parentFolderId = null, CancellationToken ct = default)
    {
        var safeFolderId = $"{parentFolderId ?? "root"}_{Sanitize(folderName)}";
        var dir = Path.Combine(_rootPath, "folders", safeFolderId);
        Directory.CreateDirectory(dir);
        return Task.FromResult(safeFolderId);
    }

    public Task<GoogleDriveResumableSession> CreateResumableUploadSessionAsync(
        string accessToken,
        string eventFolderId,
        string fileName,
        string contentType,
        long fileSizeBytes,
        string originHeader,
        CancellationToken ct = default)
    {
        var mockFileId = $"mockfile_{Guid.NewGuid():N}";
        var metaDir = Path.Combine(_rootPath, "meta");
        Directory.CreateDirectory(metaDir);

        var meta = new MockFileMeta(mockFileId, eventFolderId, fileName, contentType, fileSizeBytes);
        File.WriteAllText(Path.Combine(metaDir, $"{mockFileId}.json"), JsonSerializer.Serialize(meta));

        var uploadUri = new Uri($"{_apiBaseUrl}/api/v1/dev/mock-gdrive/upload/{mockFileId}");
        return Task.FromResult(new GoogleDriveResumableSession(uploadUri, originHeader, DateTimeOffset.UtcNow.AddHours(1)));
    }

    public async Task<GoogleDriveFileMetadata?> GetFileMetadataAsync(string accessToken, string fileId, CancellationToken ct = default)
    {
        var metaPath = Path.Combine(_rootPath, "meta", $"{Sanitize(fileId)}.json");
        var dataPath = Path.Combine(_rootPath, "files", Sanitize(fileId));
        if (!File.Exists(metaPath) || !File.Exists(dataPath))
        {
            return null;
        }

        var meta = JsonSerializer.Deserialize<MockFileMeta>(await File.ReadAllTextAsync(metaPath, ct));
        if (meta is null)
        {
            return null;
        }

        var fileInfo = new FileInfo(dataPath);
        return new GoogleDriveFileMetadata(meta.FileId, meta.Name, meta.ContentType, fileInfo.Length, [meta.FolderId]);
    }

    public Task<Stream> DownloadFileAsync(string accessToken, string fileId, CancellationToken ct = default)
    {
        var dataPath = Path.Combine(_rootPath, "files", Sanitize(fileId));
        Stream stream = File.OpenRead(dataPath);
        return Task.FromResult(stream);
    }

    public Task DeleteFileAsync(string accessToken, string fileId, CancellationToken ct = default)
    {
        var safe = Sanitize(fileId);
        var metaPath = Path.Combine(_rootPath, "meta", $"{safe}.json");
        var dataPath = Path.Combine(_rootPath, "files", safe);
        if (File.Exists(metaPath)) File.Delete(metaPath);
        if (File.Exists(dataPath)) File.Delete(dataPath);
        return Task.CompletedTask;
    }

    public Task RevokeTokenAsync(string token, CancellationToken ct = default) => Task.CompletedTask;

    public async Task SaveMockUploadedBytesAsync(string fileId, Stream body, CancellationToken ct = default)
    {
        var filesDir = Path.Combine(_rootPath, "files");
        Directory.CreateDirectory(filesDir);
        await using var fs = File.Create(Path.Combine(filesDir, Sanitize(fileId)));
        await body.CopyToAsync(fs, ct);
    }

    private static string Sanitize(string input)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(input.Where(ch => !invalid.Contains(ch) && ch != '/' && ch != '\\').ToArray());
    }

    private sealed record MockFileMeta(string FileId, string FolderId, string Name, string ContentType, long ExpectedSizeBytes);
}
