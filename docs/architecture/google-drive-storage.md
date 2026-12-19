# Google Drive Original Storage Architecture

EveryPOV saves **original event photographs directly to the organiser's connected Google Drive**, while storing fast, GPS/EXIF-stripped **WebP thumbnails** in an S3-compatible store (Cloudflare R2 in production, MinIO locally).

## Why `drive.file` Scope?
- Scope: `https://www.googleapis.com/auth/drive.file`
- Grants EveryPOV access **only** to folders and files created by EveryPOV itself (`My Drive / EveryPOV / {EventName} ({eventCode})`).
- Minimizes privacy exposure and simplifies Google OAuth verification compared to the broad `drive` scope.

## Security Model
1. Refresh tokens are encrypted at rest with ASP.NET Core Data Protection in `GoogleDriveConnections.EncryptedRefreshToken`.
2. **Guest browsers never receive the organiser's OAuth access token or refresh token.**
3. When a guest uploads a photo:
   - Frontend sends file metadata + `Idempotency-Key` to `POST /api/v1/events/{eventId}/photos/upload-session`.
   - Backend validates guest session, event status (`ACTIVE`), Google Drive connection health, file limits, and permissions.
   - Backend validates the request `Origin` against `Storage:GoogleDrive:AllowedUploadOrigins`.
   - Backend initiates a Google Drive resumable upload session (`POST https://www.googleapis.com/upload/drive/v3/files?uploadType=resumable`) passing the server-side Bearer token **and** the validated `Origin` header.
   - Google locks CORS for that session URI to the supplied `Origin` and returns the URI in the `Location` header.
   - Backend returns `{ photoId, uploadUrl, uploadMethod: "PUT", requiredHeaders, expiresAt }` to the browser.
   - Browser performs `HTTP PUT` directly to Google Drive.
   - Browser calls `POST /api/v1/events/{eventId}/photos/{photoId}/complete` with the returned `driveFileId`.
   - Backend verifies the file exists inside the event's Drive folder and queues a `PhotoProcessingJob`.
   - Background worker downloads the original from Drive, checks magic bytes/dimensions (deleting from Drive & quarantining if malformed), strips GPS/EXIF, creates a WebP thumbnail with SkiaSharp, saves it to R2/MinIO, and sets status to `READY`.

## Folder Layout in Google Drive
```text
My Drive/
└── EveryPOV/
    └── Summer Wedding (EVT-8K4P2)/
        ├── {photoId}_entrance.jpg
        └── {photoId}_ceremony.png
```

## Connecting Real Google Cloud Credentials (Later)
1. In Google Cloud Console, create or select a project and enable **Google Drive API**.
2. Configure the OAuth consent screen (External, add scopes `openid`, `email`, `https://www.googleapis.com/auth/drive.file`, add test users while in Testing mode).
3. Create an **OAuth 2.0 Client ID** (type: **Web application**).
   - Authorized redirect URI: `http://localhost:5000/api/v1/integrations/google-drive/callback` (and production URL later).
   - Authorized JavaScript origin: `http://localhost:3000` (and production URL later).
4. Set environment variables (never commit secrets):
   ```bash
   Storage__GoogleDrive__UseMock=false
   Storage__GoogleDrive__ClientId=<your-client-id>
   Storage__GoogleDrive__ClientSecret=<your-client-secret>
   ```
5. Until credentials are configured, `Storage__GoogleDrive__UseMock=true` uses `LocalMockGoogleDriveStorageService`, storing files under `.local-data/mock-gdrive/` and exposing a dev upload endpoint so the exact same upload-session -> PUT -> complete -> worker flow can be exercised locally.
