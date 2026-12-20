using System.Text;
using EveryPOV.Application.Abstractions;
using EveryPOV.Application.Common;
using EveryPOV.Application.Contracts;
using EveryPOV.Domain.Entities;
using EveryPOV.Domain.Enums;
using EveryPOV.Infrastructure.Persistence;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace EveryPOV.Api.Endpoints;

public static class GalleryEndpoints
{
    private static readonly TimeSpan ThumbnailUrlExpiry = TimeSpan.FromMinutes(15);

    public static IEndpointRouteBuilder MapGalleryEndpoints(this IEndpointRouteBuilder apiV1)
    {
        var events = apiV1.MapGroup("/events/{eventId:guid}");

        events.MapGet("/gallery", async (
            Guid eventId,
            string? cursor,
            int? limit,
            HttpContext httpContext,
            IFileStorageService thumbnailStorage,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var (participant, _, isOrganiser) = await SecurityTokenHelpers.ResolveEventAccessAsync(httpContext, db, eventId, ct);
            if (participant is null)
            {
                return Results.Json(
                    ApiResponse<object>.Fail("UNAUTHORIZED", "Join this event to view the gallery."),
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var ev = await db.Events
                .AsNoTracking()
                .Include(e => e.Permissions)
                .FirstOrDefaultAsync(e => e.Id == eventId && e.Status != EventStatus.Deleted && e.Status != EventStatus.DeletionPending, ct);

            if (ev is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found."));
            }

            var perms = ev.Permissions ?? new EventPermissions();
            if (!isOrganiser && !perms.AllowGalleryViewing)
            {
                return Results.Json(
                    ApiResponse<object>.Fail("GALLERY_DISABLED", "The organiser has restricted gallery viewing for this event."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var pageSize = Math.Clamp(limit ?? 24, 1, 60);
            var query = db.Photos
                .AsNoTracking()
                .Include(p => p.Participant)
                .Where(p => p.EventId == eventId && p.Status == PhotoStatus.Ready && p.ThumbnailKey != null && p.UploadedAt != null);

            if (!string.IsNullOrWhiteSpace(cursor) && TryDecodeCursor(cursor, out var cursorTime, out var cursorId))
            {
                query = query.Where(p =>
                    p.UploadedAt!.Value < cursorTime
                    || (p.UploadedAt!.Value == cursorTime && p.Id.CompareTo(cursorId) < 0));
            }

            var rows = await query
                .OrderByDescending(p => p.UploadedAt)
                .ThenByDescending(p => p.Id)
                .Take(pageSize + 1)
                .ToListAsync(ct);

            var hasMore = rows.Count > pageSize;
            var pageRows = hasMore ? rows.Take(pageSize).ToList() : rows;

            var items = new List<GalleryPhotoDto>(pageRows.Count);
            foreach (var p in pageRows)
            {
                var thumbUrl = await thumbnailStorage.CreateDownloadUrlAsync(p.ThumbnailKey!, ThumbnailUrlExpiry, ct: ct);
                items.Add(new GalleryPhotoDto(
                    Id: p.Id,
                    ThumbnailUrl: thumbUrl.ToString(),
                    OriginalFileName: p.OriginalFileName,
                    Width: p.Width,
                    Height: p.Height,
                    ContributorName: ResolveContributorName(p, perms, isOrganiser),
                    CanDownload: isOrganiser || perms.AllowDownloads,
                    CanDelete: isOrganiser || p.ParticipantId == participant.Id,
                    UploadedAt: p.UploadedAt!.Value));
            }

            string? nextCursor = null;
            if (hasMore && pageRows.Count > 0)
            {
                var last = pageRows[^1];
                nextCursor = EncodeCursor(last.UploadedAt!.Value, last.Id);
            }

            return Results.Ok(ApiResponse<CursorPage<GalleryPhotoDto>>.Ok(
                new CursorPage<GalleryPhotoDto>(items, nextCursor, hasMore)));
        });

        events.MapGet("/gallery/{photoId:guid}", async (
            Guid eventId,
            Guid photoId,
            HttpContext httpContext,
            IFileStorageService thumbnailStorage,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var (participant, _, isOrganiser) = await SecurityTokenHelpers.ResolveEventAccessAsync(httpContext, db, eventId, ct);
            if (participant is null)
            {
                return Results.Unauthorized();
            }

            var ev = await db.Events
                .AsNoTracking()
                .Include(e => e.Permissions)
                .FirstOrDefaultAsync(e => e.Id == eventId && e.Status != EventStatus.Deleted && e.Status != EventStatus.DeletionPending, ct);

            if (ev is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found."));
            }

            var perms = ev.Permissions ?? new EventPermissions();
            if (!isOrganiser && !perms.AllowGalleryViewing)
            {
                return Results.Forbid();
            }

            var photo = await db.Photos
                .AsNoTracking()
                .Include(p => p.Participant)
                .FirstOrDefaultAsync(p => p.Id == photoId && p.EventId == eventId && p.Status == PhotoStatus.Ready && p.ThumbnailKey != null, ct);

            if (photo is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("PHOTO_NOT_FOUND", "Photo not found."));
            }

            var thumbUrl = await thumbnailStorage.CreateDownloadUrlAsync(photo.ThumbnailKey!, ThumbnailUrlExpiry, ct: ct);
            return Results.Ok(ApiResponse<GalleryPhotoDto>.Ok(new GalleryPhotoDto(
                photo.Id,
                thumbUrl.ToString(),
                photo.OriginalFileName,
                photo.Width,
                photo.Height,
                ResolveContributorName(photo, perms, isOrganiser),
                isOrganiser || perms.AllowDownloads,
                isOrganiser || photo.ParticipantId == participant.Id,
                photo.UploadedAt ?? photo.CreatedAt)));
        });

        // Streams original photo directly from the organiser's Google Drive after checking download permission.
        events.MapGet("/photos/{photoId:guid}/download", async (
            Guid eventId,
            Guid photoId,
            HttpContext httpContext,
            IGoogleDriveStorageService driveService,
            ITokenProtector protector,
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
                .Include(p => p.Event)
                    .ThenInclude(e => e.Permissions)
                .Include(p => p.Event)
                    .ThenInclude(e => e.StorageConnection)
                .FirstOrDefaultAsync(p => p.Id == photoId && p.EventId == eventId && p.Status == PhotoStatus.Ready, ct);

            if (photo is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("PHOTO_NOT_FOUND", "Photo not found."));
            }

            var perms = photo.Event.Permissions ?? new EventPermissions();
            if (!isOrganiser && !perms.AllowDownloads)
            {
                return Results.Json(
                    ApiResponse<object>.Fail("DOWNLOADS_DISABLED", "Downloads are disabled by the event organiser."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            if (string.IsNullOrWhiteSpace(photo.DriveFileId) || photo.Event.StorageConnection is not { Status: StorageConnectionStatus.Connected } connection)
            {
                return Results.Conflict(ApiResponse<object>.Fail("STORAGE_UNAVAILABLE", "Original photo is currently unavailable from Google Drive."));
            }

            var refreshToken = protector.Unprotect(connection.EncryptedRefreshToken);
            var accessToken = await driveService.RefreshAccessTokenAsync(refreshToken, ct);
            var stream = await driveService.DownloadFileAsync(accessToken, photo.DriveFileId, ct);

            httpContext.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
            httpContext.Response.Headers.CacheControl = "private, no-store";

            return Results.File(stream, photo.ContentType, fileDownloadName: photo.OriginalFileName);
        });

        return apiV1;
    }

    private static string? ResolveContributorName(Photo photo, EventPermissions perms, bool isOrganiser)
    {
        if (isOrganiser) return photo.Participant?.DisplayName;
        if (perms.AllowAnonymousDisplay && string.IsNullOrWhiteSpace(photo.Participant?.DisplayName)) return null;
        return photo.Participant?.DisplayName;
    }

    private static string EncodeCursor(DateTimeOffset uploadedAt, Guid id)
    {
        var raw = $"{uploadedAt.UtcDateTime.Ticks}:{id:N}";
        return WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(raw));
    }

    private static bool TryDecodeCursor(string cursor, out DateTimeOffset uploadedAt, out Guid id)
    {
        uploadedAt = default;
        id = default;
        try
        {
            var raw = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(cursor));
            var parts = raw.Split(':');
            if (parts.Length != 2) return false;
            if (!long.TryParse(parts[0], out var ticks) || !Guid.TryParseExact(parts[1], "N", out id)) return false;
            uploadedAt = new DateTimeOffset(new DateTime(ticks, DateTimeKind.Utc));
            return true;
        }
        catch
        {
            return false;
        }
    }
}
