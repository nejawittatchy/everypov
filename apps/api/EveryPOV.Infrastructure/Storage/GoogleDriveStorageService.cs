using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using EveryPOV.Application.Abstractions;
using EveryPOV.Application.Options;
using Microsoft.Extensions.Options;

namespace EveryPOV.Infrastructure.Storage;

/// <summary>
/// Google Drive API v3 storage service using least-privilege drive.file OAuth 2.0 scope.
/// Initiates resumable upload sessions server-side with the browser's validated Origin header
/// so guest browsers can PUT directly to Google Drive without receiving OAuth tokens.
/// </summary>
public sealed class GoogleDriveStorageService(
    HttpClient httpClient,
    IOptions<GoogleDriveOptions> options) : IGoogleDriveStorageService
{
    private const string AuthEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string TokenEndpoint = "https://oauth2.googleapis.com/token";
    private const string RevokeEndpoint = "https://oauth2.googleapis.com/revoke";
    private const string UserInfoEndpoint = "https://openidconnect.googleapis.com/v1/userinfo";
    private const string DriveFilesEndpoint = "https://www.googleapis.com/drive/v3/files";
    private const string DriveUploadEndpoint = "https://www.googleapis.com/upload/drive/v3/files";
    private const string FolderMimeType = "application/vnd.google-apps.folder";

    private readonly GoogleDriveOptions _options = options.Value;

    public Uri BuildAuthorizationUrl(string state, string? loginHint = null)
    {
        EnsureConfigured();
        var query = new Dictionary<string, string?>
        {
            ["client_id"] = _options.ClientId,
            ["redirect_uri"] = _options.RedirectUri,
            ["response_type"] = "code",
            ["scope"] = string.Join(' ', _options.Scopes),
            ["access_type"] = "offline",
            ["prompt"] = "consent",
            ["include_granted_scopes"] = "true",
            ["state"] = state
        };

        if (!string.IsNullOrWhiteSpace(loginHint))
        {
            query["login_hint"] = loginHint;
        }

        var qs = string.Join('&', query
            .Where(kv => !string.IsNullOrEmpty(kv.Value))
            .Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value!)}"));

        return new Uri($"{AuthEndpoint}?{qs}");
    }

    public async Task<GoogleDriveTokenResult> ExchangeCodeForTokensAsync(string code, CancellationToken ct = default)
    {
        EnsureConfigured();
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["code"] = code,
            ["client_id"] = _options.ClientId,
            ["client_secret"] = _options.ClientSecret,
            ["redirect_uri"] = _options.RedirectUri,
            ["grant_type"] = "authorization_code"
        });

        using var response = await httpClient.PostAsync(TokenEndpoint, form, ct);
        response.EnsureSuccessStatusCode();
        var tokenPayload = await ReadJsonAsync<GoogleTokenResponse>(response, ct);

        using var userInfoReq = new HttpRequestMessage(HttpMethod.Get, UserInfoEndpoint);
        userInfoReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenPayload.AccessToken);
        using var userInfoRes = await httpClient.SendAsync(userInfoReq, ct);
        userInfoRes.EnsureSuccessStatusCode();
        var userInfo = await ReadJsonAsync<GoogleUserInfoResponse>(userInfoRes, ct);

        return new GoogleDriveTokenResult(
            AccessToken: tokenPayload.AccessToken,
            RefreshToken: tokenPayload.RefreshToken,
            ExpiresAt: DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, tokenPayload.ExpiresIn - 60)),
            Email: userInfo.Email ?? string.Empty,
            SubjectId: userInfo.Sub,
            Scopes: tokenPayload.Scope ?? string.Join(' ', _options.Scopes));
    }

    public async Task<string> RefreshAccessTokenAsync(string refreshToken, CancellationToken ct = default)
    {
        EnsureConfigured();
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = _options.ClientId,
            ["client_secret"] = _options.ClientSecret,
            ["refresh_token"] = refreshToken,
            ["grant_type"] = "refresh_token"
        });

        using var response = await httpClient.PostAsync(TokenEndpoint, form, ct);
        response.EnsureSuccessStatusCode();
        var tokenPayload = await ReadJsonAsync<GoogleTokenResponse>(response, ct);
        return tokenPayload.AccessToken;
    }

    public async Task<string> EnsureFolderAsync(string accessToken, string folderName, string? parentFolderId = null, CancellationToken ct = default)
    {
        var escapedName = folderName.Replace("'", "\\'");
        var q = $"name = '{escapedName}' and mimeType = '{FolderMimeType}' and trashed = false";
        if (!string.IsNullOrWhiteSpace(parentFolderId))
        {
            q += $" and '{parentFolderId.Replace("'", "\\'")}' in parents";
        }

        using var listReq = new HttpRequestMessage(HttpMethod.Get, $"{DriveFilesEndpoint}?q={Uri.EscapeDataString(q)}&fields=files(id,name)&pageSize=1");
        listReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var listRes = await httpClient.SendAsync(listReq, ct);
        listRes.EnsureSuccessStatusCode();
        var listPayload = await ReadJsonAsync<GoogleFileListResponse>(listRes, ct);

        if (listPayload.Files is { Count: > 0 })
        {
            return listPayload.Files[0].Id;
        }

        var metadata = new Dictionary<string, object>
        {
            ["name"] = folderName,
            ["mimeType"] = FolderMimeType
        };

        if (!string.IsNullOrWhiteSpace(parentFolderId))
        {
            metadata["parents"] = new[] { parentFolderId };
        }

        using var createReq = new HttpRequestMessage(HttpMethod.Post, $"{DriveFilesEndpoint}?fields=id");
        createReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        createReq.Content = new StringContent(JsonSerializer.Serialize(metadata), Encoding.UTF8, "application/json");

        using var createRes = await httpClient.SendAsync(createReq, ct);
        createRes.EnsureSuccessStatusCode();
        var created = await ReadJsonAsync<GoogleFileIdResponse>(createRes, ct);
        return created.Id;
    }

    public async Task<GoogleDriveResumableSession> CreateResumableUploadSessionAsync(
        string accessToken,
        string eventFolderId,
        string fileName,
        string contentType,
        long fileSizeBytes,
        string originHeader,
        CancellationToken ct = default)
    {
        if (!_options.AllowedUploadOrigins.Contains(originHeader, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Upload origin '{originHeader}' is not permitted.");
        }

        var metadata = new
        {
            name = fileName,
            parents = new[] { eventFolderId }
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{DriveUploadEndpoint}?uploadType=resumable&fields=id,name,size,mimeType,parents");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        req.Headers.TryAddWithoutValidation("Origin", originHeader);
        req.Headers.TryAddWithoutValidation("X-Upload-Content-Type", contentType);
        req.Headers.TryAddWithoutValidation("X-Upload-Content-Length", fileSizeBytes.ToString());
        req.Content = new StringContent(JsonSerializer.Serialize(metadata), Encoding.UTF8, "application/json");

        using var res = await httpClient.SendAsync(req, ct);
        res.EnsureSuccessStatusCode();

        if (res.Headers.Location is null)
        {
            throw new InvalidOperationException("Google Drive did not return a resumable upload Location header.");
        }

        return new GoogleDriveResumableSession(
            SessionUri: res.Headers.Location,
            ExpectedOrigin: originHeader,
            ExpiresAt: DateTimeOffset.UtcNow.AddHours(1));
    }

    public async Task<GoogleDriveFileMetadata?> GetFileMetadataAsync(string accessToken, string fileId, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{DriveFilesEndpoint}/{Uri.EscapeDataString(fileId)}?fields=id,name,mimeType,size,parents,trashed");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var res = await httpClient.SendAsync(req, ct);
        if (res.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        res.EnsureSuccessStatusCode();
        var file = await ReadJsonAsync<GoogleDriveFileResource>(res, ct);
        if (file.Trashed)
        {
            return null;
        }

        long.TryParse(file.Size, out var sizeBytes);
        return new GoogleDriveFileMetadata(
            FileId: file.Id,
            Name: file.Name,
            MimeType: file.MimeType,
            SizeBytes: sizeBytes,
            ParentFolderIds: file.Parents ?? []);
    }

    public async Task<Stream> DownloadFileAsync(string accessToken, string fileId, CancellationToken ct = default)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, $"{DriveFilesEndpoint}/{Uri.EscapeDataString(fileId)}?alt=media");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var res = await httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadAsStreamAsync(ct);
    }

    public async Task DeleteFileAsync(string accessToken, string fileId, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Delete, $"{DriveFilesEndpoint}/{Uri.EscapeDataString(fileId)}");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var res = await httpClient.SendAsync(req, ct);
        if (res.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return;
        }

        res.EnsureSuccessStatusCode();
    }

    public async Task RevokeTokenAsync(string token, CancellationToken ct = default)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = token });
        using var _ = await httpClient.PostAsync(RevokeEndpoint, form, ct);
    }

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(_options.ClientId) || string.IsNullOrWhiteSpace(_options.ClientSecret))
        {
            throw new InvalidOperationException("Google Drive OAuth ClientId/ClientSecret are not configured. Set Storage:GoogleDrive:UseMock=true for local dev.");
        }
    }

    private static async Task<T> ReadJsonAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var result = await JsonSerializer.DeserializeAsync<T>(stream, cancellationToken: ct);
        return result ?? throw new InvalidOperationException($"Empty JSON response when reading {typeof(T).Name}.");
    }

    private sealed record GoogleTokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("refresh_token")] string? RefreshToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn,
        [property: JsonPropertyName("scope")] string? Scope);

    private sealed record GoogleUserInfoResponse(
        [property: JsonPropertyName("sub")] string? Sub,
        [property: JsonPropertyName("email")] string? Email);

    private sealed record GoogleFileIdResponse([property: JsonPropertyName("id")] string Id);

    private sealed record GoogleFileListResponse([property: JsonPropertyName("files")] List<GoogleFileIdResponse>? Files);

    private sealed record GoogleDriveFileResource(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("mimeType")] string MimeType,
        [property: JsonPropertyName("size")] string? Size,
        [property: JsonPropertyName("parents")] List<string>? Parents,
        [property: JsonPropertyName("trashed")] bool Trashed);
}
