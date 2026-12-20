using System.Security.Claims;
using EveryPOV.Application.Abstractions;
using EveryPOV.Application.Common;
using EveryPOV.Application.Contracts;
using EveryPOV.Application.Options;
using EveryPOV.Domain.Entities;
using EveryPOV.Domain.Enums;
using EveryPOV.Domain.Rules;
using EveryPOV.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EveryPOV.Api.Endpoints;

public static class PhotoEndpoints
{
    public static IEndpointRouteBuilder MapPhotoEndpoints(this IEndpointRouteBuilder apiV1)
    {
        var photos = apiV1.MapGroup("/events/{eventId:guid}/photos");

        photos.MapPost("/upload-session", async (
            Guid eventId,
            CreateUploadSessionRequest request,
            HttpContext httpContext,
            IGoogleDriveStorageService driveService,
            ITokenProtector protector,
            IPlanEntitlementService entitlementService,
            IOptions<AppOptions> appOptions,
            IOptions<GoogleDriveOptions> driveOptions,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var (participant, _, isOrganiser) = await SecurityTokenHelpers.ResolveEventAccessAsync(httpContext, db, eventId, ct);
            if (participant is null)
            {
                return Results.Json(
                    ApiResponse<object>.Fail("UNAUTHORIZED", "Join this event before uploading photos."),
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var ev = await db.Events
                .Include(e => e.Permissions)
                .Include(e => e.StorageConnection)
                .FirstOrDefaultAsync(e => e.Id == eventId && e.Status != EventStatus.Deleted && e.Status != EventStatus.DeletionPending, ct);

            if (ev is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found."));
            }

            if (ev.Status != EventStatus.Active)
            {
                return Results.Conflict(ApiResponse<object>.Fail(
                    "EVENT_NOT_ACTIVE",
                    ev.Status == EventStatus.Closed
                        ? "This event is closed and no longer accepts new uploads."
                        : "This event is not open for uploads yet."));
            }

            if (ev.UploadEndsAt <= DateTimeOffset.UtcNow)
            {
                return Results.Conflict(ApiResponse<object>.Fail("UPLOAD_WINDOW_CLOSED", "The upload window for this event has closed."));
            }

            var perms = ev.Permissions ?? new EventPermissions();
            if (!isOrganiser && !perms.AllowUploads)
            {
                return Results.Json(
                    ApiResponse<object>.Fail("UPLOADS_DISABLED", "Uploads are currently disabled for this event."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var connection = ev.StorageConnection;
            if (connection is null || connection.Status != StorageConnectionStatus.Connected)
            {
                return Results.Conflict(ApiResponse<object>.Fail(
                    "GOOGLE_DRIVE_DISCONNECTED",
                    "The organiser's Google Drive is disconnected. Uploads cannot be saved right now."));
            }

            var entitlements = await entitlementService.GetEventEntitlementsAsync(ev.Id, ct);
            var normalizedContentType = request.ContentType?.Trim().ToLowerInvariant() ?? string.Empty;
            if (!entitlements.AllowedContentTypes.Contains(normalizedContentType, StringComparer.OrdinalIgnoreCase))
            {
                return Results.BadRequest(ApiResponse<object>.Fail(
                    "UNSUPPORTED_FILE_TYPE",
                    $"Unsupported format '{request.ContentType}'. Allowed formats: JPEG, PNG, and WebP."));
            }

            if (request.FileSizeBytes <= 0 || request.FileSizeBytes > entitlements.MaxFileSizeBytes)
            {
                var maxMb = entitlements.MaxFileSizeBytes / (1024 * 1024);
                return Results.BadRequest(ApiResponse<object>.Fail(
                    "FILE_TOO_LARGE",
                    $"Each photo must be between 1 byte and {maxMb} MB."));
            }

            var idempotencyKey = httpContext.Request.Headers["Idempotency-Key"].FirstOrDefault()?.Trim();
            if (string.IsNullOrWhiteSpace(idempotencyKey))
            {
                idempotencyKey = request.IdempotencyKey?.Trim();
            }
            if (idempotencyKey is { Length: > 128 })
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_IDEMPOTENCY_KEY", "Idempotency key is too long."));
            }

            Photo? photo = null;
            if (!string.IsNullOrWhiteSpace(idempotencyKey))
            {
                photo = await db.Photos
                    .FirstOrDefaultAsync(p => p.EventId == ev.Id && p.IdempotencyKey == idempotencyKey, ct);

                if (photo is not null)
                {
                    if (photo.ParticipantId != participant.Id && !isOrganiser)
                    {
                        return Results.Conflict(ApiResponse<object>.Fail("IDEMPOTENCY_CONFLICT", "Idempotency key belongs to another upload."));
                    }

                    if (photo.Status is PhotoStatus.Uploaded or PhotoStatus.Processing or PhotoStatus.Ready)
                    {
                        return Results.Ok(ApiResponse<UploadSessionResponse>.Ok(new UploadSessionResponse(
                            photo.Id, photo.Status, AlreadyUploaded: true, null, null, null, null)));
                    }
                }
            }

            if (photo is null && !isOrganiser && !perms.AllowMultipleUploads)
            {
                var existingCount = await db.Photos.CountAsync(
                    p => p.EventId == ev.Id
                         && p.ParticipantId == participant.Id
                         && p.Status != PhotoStatus.Deleted
                         && p.Status != PhotoStatus.Failed
                         && p.Status != PhotoStatus.Rejected
                         && p.Status != PhotoStatus.Quarantined,
                    ct);

                if (existingCount >= 1)
                {
                    return Results.Json(
                        ApiResponse<object>.Fail("MULTIPLE_UPLOADS_DISABLED", "This event allows only one photo per guest."),
                        statusCode: StatusCodes.Status403Forbidden);
                }
            }

            var currentStorageBytes = await db.Photos
                .Where(p => p.EventId == ev.Id && p.Status != PhotoStatus.Deleted && p.Status != PhotoStatus.Quarantined && p.Status != PhotoStatus.Rejected)
                .SumAsync(p => (long?)p.FileSize, ct) ?? 0L;

            if (photo is null && currentStorageBytes + request.FileSizeBytes > entitlements.MaxEventStorageBytes)
            {
                return Results.Conflict(ApiResponse<object>.Fail(
                    "EVENT_STORAGE_LIMIT_REACHED",
                    "This event has reached its configured storage limit."));
            }

            var rawOrigin = httpContext.Request.Headers.Origin.FirstOrDefault();
            var originHeader = !string.IsNullOrWhiteSpace(rawOrigin)
                ? rawOrigin
                : appOptions.Value.WebBaseUrl.TrimEnd('/');

            if (!driveOptions.Value.AllowedUploadOrigins.Contains(originHeader, StringComparer.OrdinalIgnoreCase))
            {
                return Results.BadRequest(ApiResponse<object>.Fail(
                    "ORIGIN_NOT_ALLOWED",
                    $"Browser origin '{originHeader}' is not permitted for direct Google Drive uploads."));
            }

            var sanitizedOriginalName = SanitizeFileName(request.FileName, normalizedContentType);
            if (photo is null)
            {
                photo = new Photo
                {
                    Id = Guid.NewGuid(),
                    EventId = ev.Id,
                    ParticipantId = participant.Id,
                    IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey,
                    OriginalFileName = sanitizedOriginalName,
                    StorageProvider = StorageProviderType.GoogleDrive,
                    ContentType = normalizedContentType,
                    FileSize = request.FileSizeBytes,
                    Status = PhotoStatus.Pending,
                    CreatedAt = DateTimeOffset.UtcNow
                };
                db.Photos.Add(photo);
            }

            var refreshToken = protector.Unprotect(connection.EncryptedRefreshToken);
            var accessToken = await driveService.RefreshAccessTokenAsync(refreshToken, ct);

            if (string.IsNullOrWhiteSpace(ev.DriveFolderId))
            {
                var rootFolderId = connection.RootFolderId;
                if (string.IsNullOrWhiteSpace(rootFolderId))
                {
                    rootFolderId = await driveService.EnsureFolderAsync(accessToken, driveOptions.Value.RootFolderName, null, ct);
                    connection.RootFolderId = rootFolderId;
                }

                var folderLabel = $"{SanitizeFolderName(ev.Name)} ({ev.AccessCode})";
                ev.DriveFolderId = await driveService.EnsureFolderAsync(accessToken, folderLabel, rootFolderId, ct);
            }

            var driveFileName = $"{photo.Id:N}_{sanitizedOriginalName}";
            var session = await driveService.CreateResumableUploadSessionAsync(
                accessToken,
                ev.DriveFolderId,
                driveFileName,
                normalizedContentType,
                request.FileSizeBytes,
                originHeader,
                ct);

            photo.Status = PhotoStatus.Uploading;
            photo.StatusReason = null;
            await db.SaveChangesAsync(ct);

            var headers = new Dictionary<string, string>
            {
                ["Content-Type"] = normalizedContentType
            };

            return Results.Ok(ApiResponse<UploadSessionResponse>.Ok(new UploadSessionResponse(
                PhotoId: photo.Id,
                Status: photo.Status,
                AlreadyUploaded: false,
                UploadUrl: session.SessionUri.ToString(),
                UploadMethod: "PUT",
                RequiredHeaders: headers,
                ExpiresAt: session.ExpiresAt)));
        }).RequireRateLimiting("uploads");

        photos.MapPost("/{photoId:guid}/complete", async (
            Guid eventId,
            Guid photoId,
            CompleteUploadRequest request,
            HttpContext httpContext,
            IGoogleDriveStorageService driveService,
            ITokenProtector protector,
            IPlanEntitlementService entitlementService,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var (participant, _, isOrganiser) = await SecurityTokenHelpers.ResolveEventAccessAsync(httpContext, db, eventId, ct);
            if (participant is null)
            {
                return Results.Json(
                    ApiResponse<object>.Fail("UNAUTHORIZED", "Join this event before completing uploads."),
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var photo = await db.Photos
                .Include(p => p.Event)
                    .ThenInclude(e => e.StorageConnection)
                .Include(p => p.Participant)
                .FirstOrDefaultAsync(p => p.Id == photoId && p.EventId == eventId, ct);

            if (photo is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("PHOTO_NOT_FOUND", "Upload session not found."));
            }

            if (photo.ParticipantId != participant.Id && !isOrganiser)
            {
                return Results.Json(
                    ApiResponse<object>.Fail("FORBIDDEN", "You cannot complete another guest's upload."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            if (photo.Status is PhotoStatus.Uploaded or PhotoStatus.Processing or PhotoStatus.Ready)
            {
                return Results.Accepted(
                    $"/api/v1/events/{eventId}/photos/{photo.Id}",
                    ApiResponse<PhotoStatusDto>.Ok(ToStatusDto(photo)));
            }

            if (photo.Event.Status != EventStatus.Active)
            {
                return Results.Conflict(ApiResponse<object>.Fail(
                    "EVENT_CLOSED",
                    "This event closed before the upload could be finalized."));
            }

            if (string.IsNullOrWhiteSpace(request.DriveFileId))
            {
                return Results.BadRequest(ApiResponse<object>.Fail("MISSING_DRIVE_FILE_ID", "Google Drive file ID is required."));
            }

            var connection = photo.Event.StorageConnection;
            if (connection is null || connection.Status != StorageConnectionStatus.Connected)
            {
                return Results.Conflict(ApiResponse<object>.Fail(
                    "GOOGLE_DRIVE_DISCONNECTED",
                    "The organiser's Google Drive is disconnected."));
            }

            var refreshToken = protector.Unprotect(connection.EncryptedRefreshToken);
            var accessToken = await driveService.RefreshAccessTokenAsync(refreshToken, ct);
            var meta = await driveService.GetFileMetadataAsync(accessToken, request.DriveFileId.Trim(), ct);

            if (meta is null)
            {
                return Results.BadRequest(ApiResponse<object>.Fail(
                    "UPLOAD_NOT_FOUND_IN_DRIVE",
                    "Uploaded file could not be verified in Google Drive. Please retry uploading."));
            }

            if (!string.IsNullOrWhiteSpace(photo.Event.DriveFolderId) &&
                !meta.ParentFolderIds.Contains(photo.Event.DriveFolderId, StringComparer.Ordinal))
            {
                return Results.BadRequest(ApiResponse<object>.Fail(
                    "INVALID_DRIVE_FOLDER",
                    "The uploaded file does not belong to this event's Google Drive folder."));
            }

            var entitlements = await entitlementService.GetEventEntitlementsAsync(eventId, ct);
            if (meta.SizeBytes <= 0 || meta.SizeBytes > entitlements.MaxFileSizeBytes)
            {
                await driveService.DeleteFileAsync(accessToken, meta.FileId, ct);
                photo.Status = PhotoStatus.Rejected;
                photo.StatusReason = "Uploaded file size exceeded the allowed limit.";
                await db.SaveChangesAsync(ct);
                return Results.BadRequest(ApiResponse<object>.Fail("FILE_TOO_LARGE", photo.StatusReason));
            }

            var now = DateTimeOffset.UtcNow;
            photo.DriveFileId = meta.FileId;
            photo.FileSize = meta.SizeBytes;
            photo.Status = PhotoStatus.Uploaded;
            photo.StatusReason = null;
            photo.UploadedAt = now;

            var hasActiveJob = await db.PhotoProcessingJobs.AnyAsync(
                j => j.PhotoId == photo.Id
                     && j.JobType == PhotoJobType.ValidateAndThumbnail
                     && (j.Status == JobStatus.Queued || j.Status == JobStatus.Processing),
                ct);

            if (!hasActiveJob)
            {
                db.PhotoProcessingJobs.Add(new PhotoProcessingJob
                {
                    PhotoId = photo.Id,
                    JobType = PhotoJobType.ValidateAndThumbnail,
                    Status = JobStatus.Queued,
                    NextAttemptAt = now
                });
            }

            await db.SaveChangesAsync(ct);

            return Results.Accepted(
                $"/api/v1/events/{eventId}/photos/{photo.Id}",
                ApiResponse<PhotoStatusDto>.Ok(ToStatusDto(photo)));
        }).RequireRateLimiting("uploads");

        photos.MapGet("/", async (
            Guid eventId,
            HttpContext httpContext,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var (participant, _, isOrganiser) = await SecurityTokenHelpers.ResolveEventAccessAsync(httpContext, db, eventId, ct);
            if (participant is null)
            {
                return Results.Unauthorized();
            }

            var query = db.Photos
                .AsNoTracking()
                .Include(p => p.Participant)
                .Where(p => p.EventId == eventId && p.Status != PhotoStatus.Deleted);

            if (!isOrganiser)
            {
                // Guests only see their own upload status items here; public gallery is /gallery.
                query = query.Where(p => p.ParticipantId == participant.Id);
            }

            var items = await query
                .OrderByDescending(p => p.CreatedAt)
                .Take(100)
                .Select(p => new PhotoStatusDto(
                    p.Id,
                    p.EventId,
                    p.ParticipantId,
                    p.OriginalFileName,
                    p.ContentType,
                    p.FileSize,
                    p.Width,
                    p.Height,
                    p.Status,
                    p.StatusReason,
                    p.Participant.DisplayName,
                    p.CreatedAt,
                    p.UploadedAt,
                    p.ProcessedAt))
                .ToListAsync(ct);

            return Results.Ok(ApiResponse<IReadOnlyList<PhotoStatusDto>>.Ok(items));
        });

        photos.MapGet("/{photoId:guid}", async (
            Guid eventId,
            Guid photoId,
            HttpContext httpContext,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var (participant, _, isOrganiser) = await SecurityTokenHelpers.ResolveEventAccessAsync(httpContext, db, eventId, ct);
            if (participant is null)
            {
                return Results.Unauthorized();
            }

            var photo = await db.Photos
                .AsNoTracking()
                .Include(p => p.Participant)
                .FirstOrDefaultAsync(p => p.Id == photoId && p.EventId == eventId && p.Status != PhotoStatus.Deleted, ct);

            if (photo is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("PHOTO_NOT_FOUND", "Photo not found."));
            }

            if (!isOrganiser && photo.ParticipantId != participant.Id)
            {
                return Results.Forbid();
            }

            return Results.Ok(ApiResponse<PhotoStatusDto>.Ok(ToStatusDto(photo)));
        });

        photos.MapPost("/{photoId:guid}/retry", async (
            Guid eventId,
            Guid photoId,
            ClaimsPrincipal principal,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var photo = await db.Photos
                .Include(p => p.Event)
                .Include(p => p.Participant)
                .FirstOrDefaultAsync(p => p.Id == photoId && p.EventId == eventId && p.Event.OwnerId == userId.Value, ct);

            if (photo is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("PHOTO_NOT_FOUND", "Photo not found."));
            }

            if (string.IsNullOrWhiteSpace(photo.DriveFileId) || photo.Status != PhotoStatus.Failed)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("NOT_RETRYABLE", "Only failed uploads with a stored Drive file can be retried."));
            }

            if (!StateTransitions.CanTransitionPhoto(photo.Status, PhotoStatus.Processing) && photo.Status != PhotoStatus.Failed)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_TRANSITION", "Photo cannot be retried from its current state."));
            }

            photo.Status = PhotoStatus.Uploaded;
            photo.StatusReason = null;
            db.PhotoProcessingJobs.Add(new PhotoProcessingJob
            {
                PhotoId = photo.Id,
                JobType = PhotoJobType.ValidateAndThumbnail,
                Status = JobStatus.Queued,
                NextAttemptAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(ct);

            return Results.Accepted(
                $"/api/v1/events/{eventId}/photos/{photo.Id}",
                ApiResponse<PhotoStatusDto>.Ok(ToStatusDto(photo)));
        }).RequireAuthorization().RequireCsrf();

        photos.MapDelete("/{photoId:guid}", async (
            Guid eventId,
            Guid photoId,
            HttpContext httpContext,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var (participant, _, isOrganiser) = await SecurityTokenHelpers.ResolveEventAccessAsync(httpContext, db, eventId, ct);
            if (participant is null)
            {
                return Results.Unauthorized();
            }

            var photo = await db.Photos
                .FirstOrDefaultAsync(p => p.Id == photoId && p.EventId == eventId && p.Status != PhotoStatus.Deleted, ct);

            if (photo is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("PHOTO_NOT_FOUND", "Photo not found."));
            }

            if (!isOrganiser && photo.ParticipantId != participant.Id)
            {
                return Results.Forbid();
            }

            photo.Status = PhotoStatus.Deleted;
            photo.DeletedAt = DateTimeOffset.UtcNow;

            if (!string.IsNullOrWhiteSpace(photo.DriveFileId) || !string.IsNullOrWhiteSpace(photo.ThumbnailKey))
            {
                db.PhotoProcessingJobs.Add(new PhotoProcessingJob
                {
                    PhotoId = photo.Id,
                    JobType = PhotoJobType.DeleteStorageObjects,
                    Status = JobStatus.Queued,
                    NextAttemptAt = DateTimeOffset.UtcNow
                });
            }

            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = httpContext.User.GetUserId(),
                EventId = eventId,
                Action = "PHOTO_DELETED",
                TargetType = "Photo",
                TargetId = photo.Id.ToString()
            });
            await db.SaveChangesAsync(ct);

            return Results.Ok(ApiResponse<object>.Ok(new { deleted = true }));
        });

        return apiV1;
    }

    private static string SanitizeFileName(string? fileName, string contentType)
    {
        var ext = contentType switch
        {
            "image/png" => ".png",
            "image/webp" => ".webp",
            _ => ".jpg"
        };

        if (string.IsNullOrWhiteSpace(fileName))
        {
            return $"photo{ext}";
        }

        var baseName = Path.GetFileNameWithoutExtension(fileName);
        var clean = new string(baseName
            .Where(c => char.IsLetterOrDigit(c) || c is '-' or '_' or ' ')
            .Take(80)
            .ToArray()).Trim();

        return string.IsNullOrWhiteSpace(clean) ? $"photo{ext}" : $"{clean}{ext}";
    }

    private static string SanitizeFolderName(string input)
    {
        var clean = string.Concat(input.Where(c => !char.IsControl(c) && c != '/' && c != '\\')).Trim();
        return clean.Length > 80 ? clean[..80] : clean;
    }

    private static PhotoStatusDto ToStatusDto(Photo p) =>
        new(
            p.Id,
            p.EventId,
            p.ParticipantId,
            p.OriginalFileName,
            p.ContentType,
            p.FileSize,
            p.Width,
            p.Height,
            p.Status,
            p.StatusReason,
            p.Participant?.DisplayName,
            p.CreatedAt,
            p.UploadedAt,
            p.ProcessedAt);
}
