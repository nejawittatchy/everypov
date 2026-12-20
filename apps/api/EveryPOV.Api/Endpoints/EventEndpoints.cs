using System.Security.Claims;
using System.Security.Cryptography;
using EveryPOV.Application.Abstractions;
using EveryPOV.Application.Common;
using EveryPOV.Application.Contracts;
using EveryPOV.Application.Options;
using EveryPOV.Domain.Entities;
using EveryPOV.Domain.Enums;
using EveryPOV.Domain.Rules;
using EveryPOV.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EveryPOV.Api.Endpoints;

public static class EventEndpoints
{
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // Ambiguity-free characters
    private static readonly PasswordHasher<Event> EventPasswordHasher = new();

    public static IEndpointRouteBuilder MapEventEndpoints(this IEndpointRouteBuilder apiV1)
    {
        var events = apiV1.MapGroup("/events");

        // Public non-sensitive lookup for QR/link entry page (/e/{eventCode})
        events.MapGet("/by-code/{eventCode}", async (
            string eventCode,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var normalized = eventCode.Trim().ToUpperInvariant();
            var ev = await db.Events
                .AsNoTracking()
                .Include(e => e.Permissions)
                .Include(e => e.StorageConnection)
                .FirstOrDefaultAsync(e => e.AccessCode == normalized && e.Status != EventStatus.Deleted && e.Status != EventStatus.DeletionPending, ct);

            if (ev is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found or no longer available."));
            }

            var perms = ev.Permissions ?? new EventPermissions();
            var driveReady = ev.StorageConnection is { Status: StorageConnectionStatus.Connected } && !string.IsNullOrWhiteSpace(ev.DriveFolderId);
            var acceptsNow = ev.Status == EventStatus.Active
                             && perms.AllowUploads
                             && driveReady
                             && ev.UploadEndsAt > DateTimeOffset.UtcNow;

            var dto = new PublicEventInfoDto(
                AccessCode: ev.AccessCode,
                Name: ev.Name,
                Description: ev.Description,
                EventDate: ev.EventDate,
                TimeZoneId: ev.TimeZoneId,
                Location: ev.Location,
                Status: ev.Status,
                Visibility: ev.Visibility,
                UploadEndsAt: ev.UploadEndsAt,
                RequiresPassword: !string.IsNullOrEmpty(ev.PasswordHash),
                RequiresDisplayName: perms.RequireDisplayName,
                AllowsUploads: perms.AllowUploads,
                AllowsGalleryViewing: perms.AllowGalleryViewing,
                AllowsDownloads: perms.AllowDownloads,
                AcceptsContributionsNow: acceptsNow);

            return Results.Ok(ApiResponse<PublicEventInfoDto>.Ok(dto));
        });

        events.MapGet("/", async (
            ClaimsPrincipal principal,
            IOptions<AppOptions> appOptions,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var webBase = appOptions.Value.WebBaseUrl.TrimEnd('/');
            var items = await db.Events
                .AsNoTracking()
                .Include(e => e.StorageConnection)
                .Where(e => e.OwnerId == userId.Value && e.Status != EventStatus.Deleted)
                .OrderByDescending(e => e.CreatedAt)
                .Select(e => new EventSummaryDto(
                    e.Id,
                    e.Name,
                    e.AccessCode,
                    $"{webBase}/e/{e.AccessCode}",
                    e.EventDate,
                    e.TimeZoneId,
                    e.Location,
                    e.Visibility,
                    e.Status,
                    e.UploadEndsAt,
                    e.PasswordHash != null && e.PasswordHash != "",
                    e.StorageConnection != null && e.StorageConnection.Status == StorageConnectionStatus.Connected,
                    e.Photos.Count(p => p.Status != PhotoStatus.Deleted),
                    e.Participants.Count(p => p.Status == ParticipantStatus.Active),
                    e.CreatedAt))
                .ToListAsync(ct);

            return Results.Ok(ApiResponse<IReadOnlyList<EventSummaryDto>>.Ok(items));
        }).RequireAuthorization();

        events.MapPost("/", async (
            CreateEventRequest request,
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            IGoogleDriveStorageService driveService,
            ITokenProtector protector,
            IOptions<AppOptions> appOptions,
            IOptions<GoogleDriveOptions> driveOptions,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var name = request.Name?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name) || name.Length > 200)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_NAME", "Event name must be between 1 and 200 characters."));
            }

            if (request.UploadEndsAt <= DateTimeOffset.UtcNow.AddMinutes(-5))
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_UPLOAD_END", "Upload closing date must be in the future."));
            }

            var driveConnection = await db.GoogleDriveConnections
                .Where(c => c.UserId == userId.Value && c.Status == StorageConnectionStatus.Connected)
                .OrderByDescending(c => c.UpdatedAt)
                .FirstOrDefaultAsync(ct);

            if (request.ActivateImmediately && driveConnection is null)
            {
                return Results.BadRequest(ApiResponse<object>.Fail(
                    "GOOGLE_DRIVE_REQUIRED",
                    "Connect your Google Drive before activating an event to accept guest photos."));
            }

            var accessCode = await GenerateUniqueAccessCodeAsync(db, ct);
            var ev = new Event
            {
                Id = Guid.NewGuid(),
                OwnerId = userId.Value,
                StorageConnectionId = driveConnection?.Id,
                StorageProvider = StorageProviderType.GoogleDrive,
                Name = name,
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                EventDate = request.EventDate.ToUniversalTime(),
                TimeZoneId = string.IsNullOrWhiteSpace(request.TimeZoneId) ? "UTC" : request.TimeZoneId.Trim(),
                Location = string.IsNullOrWhiteSpace(request.Location) ? null : request.Location.Trim(),
                AccessCode = accessCode,
                Visibility = request.Visibility,
                Status = request.ActivateImmediately ? EventStatus.Active : EventStatus.Draft,
                UploadEndsAt = request.UploadEndsAt.ToUniversalTime(),
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };

            if (!string.IsNullOrWhiteSpace(request.Password))
            {
                ev.PasswordHash = EventPasswordHasher.HashPassword(ev, request.Password);
            }

            var permsReq = request.Permissions;
            ev.Permissions = new EventPermissions
            {
                EventId = ev.Id,
                AllowUploads = permsReq?.AllowUploads ?? true,
                AllowGalleryViewing = permsReq?.AllowGalleryViewing ?? true,
                AllowDownloads = permsReq?.AllowDownloads ?? false,
                AllowAnonymousDisplay = permsReq?.AllowAnonymousDisplay ?? true,
                RequireApproval = permsReq?.RequireApproval ?? false,
                AllowMultipleUploads = permsReq?.AllowMultipleUploads ?? true,
                RequireDisplayName = permsReq?.RequireDisplayName ?? false,
                UpdatedAt = DateTimeOffset.UtcNow
            };

            if (driveConnection is not null)
            {
                ev.DriveFolderId = await EnsureEventDriveFolderAsync(ev, driveConnection, driveService, protector, driveOptions.Value, ct);
            }

            var user = await userManager.FindByIdAsync(userId.Value.ToString());
            ev.Participants.Add(new Participant
            {
                EventId = ev.Id,
                UserId = userId.Value,
                DisplayName = user?.DisplayName ?? "Organiser",
                Role = ParticipantRole.Organiser,
                Status = ParticipantStatus.Active
            });

            db.Events.Add(ev);
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = userId.Value,
                EventId = ev.Id,
                Action = "EVENT_CREATED",
                TargetType = "Event",
                TargetId = ev.Id.ToString()
            });
            await db.SaveChangesAsync(ct);

            var detail = ToDetailDto(ev, driveConnection, appOptions.Value.WebBaseUrl, 0, 1);
            return Results.Created($"/api/v1/events/{ev.Id}", ApiResponse<EventDetailDto>.Ok(detail));
        }).RequireAuthorization().RequireCsrf();

        events.MapGet("/{eventId:guid}", async (
            Guid eventId,
            ClaimsPrincipal principal,
            IOptions<AppOptions> appOptions,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var ev = await db.Events
                .AsNoTracking()
                .Include(e => e.Permissions)
                .Include(e => e.StorageConnection)
                .FirstOrDefaultAsync(e => e.Id == eventId && e.OwnerId == userId.Value && e.Status != EventStatus.Deleted, ct);

            if (ev is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found."));
            }

            var photoCount = await db.Photos.CountAsync(p => p.EventId == ev.Id && p.Status != PhotoStatus.Deleted, ct);
            var participantCount = await db.Participants.CountAsync(p => p.EventId == ev.Id && p.Status == ParticipantStatus.Active, ct);

            return Results.Ok(ApiResponse<EventDetailDto>.Ok(
                ToDetailDto(ev, ev.StorageConnection, appOptions.Value.WebBaseUrl, photoCount, participantCount)));
        }).RequireAuthorization();

        events.MapPut("/{eventId:guid}", async (
            Guid eventId,
            UpdateEventRequest request,
            ClaimsPrincipal principal,
            IOptions<AppOptions> appOptions,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var ev = await db.Events
                .Include(e => e.Permissions)
                .Include(e => e.StorageConnection)
                .FirstOrDefaultAsync(e => e.Id == eventId && e.OwnerId == userId.Value && e.Status != EventStatus.Deleted, ct);

            if (ev is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found."));
            }

            var name = request.Name?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name) || name.Length > 200)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_NAME", "Event name must be between 1 and 200 characters."));
            }

            ev.Name = name;
            ev.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            ev.EventDate = request.EventDate.ToUniversalTime();
            ev.TimeZoneId = string.IsNullOrWhiteSpace(request.TimeZoneId) ? "UTC" : request.TimeZoneId.Trim();
            ev.Location = string.IsNullOrWhiteSpace(request.Location) ? null : request.Location.Trim();
            ev.Visibility = request.Visibility;
            ev.UploadEndsAt = request.UploadEndsAt.ToUniversalTime();
            ev.UpdatedAt = DateTimeOffset.UtcNow;

            if (request.ClearPassword)
            {
                ev.PasswordHash = null;
            }
            else if (!string.IsNullOrWhiteSpace(request.NewPassword))
            {
                ev.PasswordHash = EventPasswordHasher.HashPassword(ev, request.NewPassword);
            }

            ev.Permissions ??= new EventPermissions { EventId = ev.Id };
            ev.Permissions.AllowUploads = request.Permissions.AllowUploads;
            ev.Permissions.AllowGalleryViewing = request.Permissions.AllowGalleryViewing;
            ev.Permissions.AllowDownloads = request.Permissions.AllowDownloads;
            ev.Permissions.AllowAnonymousDisplay = request.Permissions.AllowAnonymousDisplay;
            ev.Permissions.RequireApproval = request.Permissions.RequireApproval;
            ev.Permissions.AllowMultipleUploads = request.Permissions.AllowMultipleUploads;
            ev.Permissions.RequireDisplayName = request.Permissions.RequireDisplayName;
            ev.Permissions.UpdatedAt = DateTimeOffset.UtcNow;

            await db.SaveChangesAsync(ct);

            var photoCount = await db.Photos.CountAsync(p => p.EventId == ev.Id && p.Status != PhotoStatus.Deleted, ct);
            var participantCount = await db.Participants.CountAsync(p => p.EventId == ev.Id && p.Status == ParticipantStatus.Active, ct);

            return Results.Ok(ApiResponse<EventDetailDto>.Ok(
                ToDetailDto(ev, ev.StorageConnection, appOptions.Value.WebBaseUrl, photoCount, participantCount)));
        }).RequireAuthorization().RequireCsrf();

        events.MapPost("/{eventId:guid}/activate", async (
            Guid eventId,
            ClaimsPrincipal principal,
            IGoogleDriveStorageService driveService,
            ITokenProtector protector,
            IOptions<AppOptions> appOptions,
            IOptions<GoogleDriveOptions> driveOptions,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var ev = await db.Events
                .Include(e => e.Permissions)
                .Include(e => e.StorageConnection)
                .FirstOrDefaultAsync(e => e.Id == eventId && e.OwnerId == userId.Value && e.Status != EventStatus.Deleted, ct);

            if (ev is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found."));
            }

            if (!StateTransitions.CanTransitionEvent(ev.Status, EventStatus.Active))
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_TRANSITION", $"Cannot activate an event in {ev.Status} state."));
            }

            var driveConnection = await db.GoogleDriveConnections
                .Where(c => c.UserId == userId.Value && c.Status == StorageConnectionStatus.Connected)
                .OrderByDescending(c => c.UpdatedAt)
                .FirstOrDefaultAsync(ct);

            if (driveConnection is null)
            {
                return Results.BadRequest(ApiResponse<object>.Fail(
                    "GOOGLE_DRIVE_REQUIRED",
                    "Connect your Google Drive before activating this event."));
            }

            ev.StorageConnectionId = driveConnection.Id;
            ev.StorageConnection = driveConnection;
            ev.DriveFolderId ??= await EnsureEventDriveFolderAsync(ev, driveConnection, driveService, protector, driveOptions.Value, ct);
            ev.Status = EventStatus.Active;
            ev.UpdatedAt = DateTimeOffset.UtcNow;

            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = userId.Value,
                EventId = ev.Id,
                Action = "EVENT_ACTIVATED",
                TargetType = "Event",
                TargetId = ev.Id.ToString()
            });
            await db.SaveChangesAsync(ct);

            var photoCount = await db.Photos.CountAsync(p => p.EventId == ev.Id && p.Status != PhotoStatus.Deleted, ct);
            var participantCount = await db.Participants.CountAsync(p => p.EventId == ev.Id && p.Status == ParticipantStatus.Active, ct);

            return Results.Ok(ApiResponse<EventDetailDto>.Ok(
                ToDetailDto(ev, driveConnection, appOptions.Value.WebBaseUrl, photoCount, participantCount)));
        }).RequireAuthorization().RequireCsrf();

        events.MapPost("/{eventId:guid}/close", async (
            Guid eventId,
            ClaimsPrincipal principal,
            IOptions<AppOptions> appOptions,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var ev = await db.Events
                .Include(e => e.Permissions)
                .Include(e => e.StorageConnection)
                .FirstOrDefaultAsync(e => e.Id == eventId && e.OwnerId == userId.Value && e.Status != EventStatus.Deleted, ct);

            if (ev is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found."));
            }

            if (!StateTransitions.CanTransitionEvent(ev.Status, EventStatus.Closed))
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_TRANSITION", $"Cannot close an event in {ev.Status} state."));
            }

            ev.Status = EventStatus.Closed;
            ev.UpdatedAt = DateTimeOffset.UtcNow;
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = userId.Value,
                EventId = ev.Id,
                Action = "EVENT_CLOSED",
                TargetType = "Event",
                TargetId = ev.Id.ToString()
            });
            await db.SaveChangesAsync(ct);

            var photoCount = await db.Photos.CountAsync(p => p.EventId == ev.Id && p.Status != PhotoStatus.Deleted, ct);
            var participantCount = await db.Participants.CountAsync(p => p.EventId == ev.Id && p.Status == ParticipantStatus.Active, ct);

            return Results.Ok(ApiResponse<EventDetailDto>.Ok(
                ToDetailDto(ev, ev.StorageConnection, appOptions.Value.WebBaseUrl, photoCount, participantCount)));
        }).RequireAuthorization().RequireCsrf();

        events.MapPost("/{eventId:guid}/reopen", async (
            Guid eventId,
            ClaimsPrincipal principal,
            IOptions<AppOptions> appOptions,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var ev = await db.Events
                .Include(e => e.Permissions)
                .Include(e => e.StorageConnection)
                .FirstOrDefaultAsync(e => e.Id == eventId && e.OwnerId == userId.Value && e.Status != EventStatus.Deleted, ct);

            if (ev is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found."));
            }

            if (!StateTransitions.CanTransitionEvent(ev.Status, EventStatus.Active))
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_TRANSITION", $"Cannot reopen an event in {ev.Status} state."));
            }

            var driveConnected = await db.GoogleDriveConnections.AnyAsync(
                c => c.UserId == userId.Value && c.Status == StorageConnectionStatus.Connected, ct);

            if (!driveConnected)
            {
                return Results.BadRequest(ApiResponse<object>.Fail(
                    "GOOGLE_DRIVE_REQUIRED",
                    "Reconnect your Google Drive before reopening this event."));
            }

            ev.Status = EventStatus.Active;
            ev.UpdatedAt = DateTimeOffset.UtcNow;
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = userId.Value,
                EventId = ev.Id,
                Action = "EVENT_REOPENED",
                TargetType = "Event",
                TargetId = ev.Id.ToString()
            });
            await db.SaveChangesAsync(ct);

            var photoCount = await db.Photos.CountAsync(p => p.EventId == ev.Id && p.Status != PhotoStatus.Deleted, ct);
            var participantCount = await db.Participants.CountAsync(p => p.EventId == ev.Id && p.Status == ParticipantStatus.Active, ct);

            return Results.Ok(ApiResponse<EventDetailDto>.Ok(
                ToDetailDto(ev, ev.StorageConnection, appOptions.Value.WebBaseUrl, photoCount, participantCount)));
        }).RequireAuthorization().RequireCsrf();

        events.MapDelete("/{eventId:guid}", async (
            Guid eventId,
            ClaimsPrincipal principal,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var ev = await db.Events
                .Include(e => e.GuestSessions)
                .Include(e => e.Invitations)
                .Include(e => e.Photos)
                .FirstOrDefaultAsync(e => e.Id == eventId && e.OwnerId == userId.Value && e.Status != EventStatus.Deleted, ct);

            if (ev is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found."));
            }

            if (ev.Status == EventStatus.DeletionPending)
            {
                return Results.Ok(ApiResponse<object>.Ok(new { status = EventStatus.DeletionPending }));
            }

            var now = DateTimeOffset.UtcNow;
            ev.Status = EventStatus.DeletionPending;
            ev.DeletedAt = now;
            ev.UpdatedAt = now;

            foreach (var session in ev.GuestSessions.Where(s => s.RevokedAt == null))
            {
                session.RevokedAt = now;
            }

            foreach (var inv in ev.Invitations.Where(i => i.Status == InvitationStatus.Active))
            {
                inv.Status = InvitationStatus.Revoked;
            }

            foreach (var photo in ev.Photos.Where(p => p.Status != PhotoStatus.Deleted))
            {
                db.PhotoProcessingJobs.Add(new PhotoProcessingJob
                {
                    PhotoId = photo.Id,
                    JobType = PhotoJobType.DeleteStorageObjects,
                    Status = JobStatus.Queued,
                    NextAttemptAt = now
                });
            }

            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = userId.Value,
                EventId = ev.Id,
                Action = "EVENT_DELETION_REQUESTED",
                TargetType = "Event",
                TargetId = ev.Id.ToString()
            });
            await db.SaveChangesAsync(ct);

            return Results.Accepted($"/api/v1/events/{ev.Id}", ApiResponse<object>.Ok(new { status = EventStatus.DeletionPending }));
        }).RequireAuthorization().RequireCsrf();

        return apiV1;
    }

    private static async Task<string> EnsureEventDriveFolderAsync(
        Event ev,
        GoogleDriveConnection connection,
        IGoogleDriveStorageService driveService,
        ITokenProtector protector,
        GoogleDriveOptions driveOptions,
        CancellationToken ct)
    {
        var refreshToken = protector.Unprotect(connection.EncryptedRefreshToken);
        var accessToken = await driveService.RefreshAccessTokenAsync(refreshToken, ct);
        var rootFolderId = connection.RootFolderId;
        if (string.IsNullOrWhiteSpace(rootFolderId))
        {
            rootFolderId = await driveService.EnsureFolderAsync(accessToken, driveOptions.RootFolderName, null, ct);
            connection.RootFolderId = rootFolderId;
        }

        var safeName = string.Concat(ev.Name.Where(c => !char.IsControl(c) && c != '/' && c != '\\')).Trim();
        if (safeName.Length > 80) safeName = safeName[..80];
        var folderName = $"{safeName} ({ev.AccessCode})";
        return await driveService.EnsureFolderAsync(accessToken, folderName, rootFolderId, ct);
    }

    private static async Task<string> GenerateUniqueAccessCodeAsync(EveryPovDbContext db, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var candidate = $"EVT-{RandomNumberGenerator.GetString(CodeAlphabet, 6)}";
            if (!await db.Events.AnyAsync(e => e.AccessCode == candidate, ct))
            {
                return candidate;
            }
        }

        return $"EVT-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
    }

    private static EventDetailDto ToDetailDto(
        Event ev,
        GoogleDriveConnection? driveConnection,
        string webBaseUrl,
        int photoCount,
        int participantCount)
    {
        var perms = ev.Permissions ?? new EventPermissions();
        return new EventDetailDto(
            Id: ev.Id,
            Name: ev.Name,
            Description: ev.Description,
            AccessCode: ev.AccessCode,
            ShareUrl: $"{webBaseUrl.TrimEnd('/')}/e/{ev.AccessCode}",
            EventDate: ev.EventDate,
            TimeZoneId: ev.TimeZoneId,
            Location: ev.Location,
            Visibility: ev.Visibility,
            Status: ev.Status,
            UploadEndsAt: ev.UploadEndsAt,
            HasPassword: !string.IsNullOrEmpty(ev.PasswordHash),
            StorageProvider: ev.StorageProvider,
            DriveConnected: driveConnection is { Status: StorageConnectionStatus.Connected },
            DriveAccountEmail: driveConnection?.Status == StorageConnectionStatus.Connected ? driveConnection.GoogleAccountEmail : null,
            HasDriveFolder: !string.IsNullOrWhiteSpace(ev.DriveFolderId),
            Permissions: new EventPermissionsDto(
                perms.AllowUploads,
                perms.AllowGalleryViewing,
                perms.AllowDownloads,
                perms.AllowAnonymousDisplay,
                perms.RequireApproval,
                perms.AllowMultipleUploads,
                perms.RequireDisplayName),
            PhotoCount: photoCount,
            ParticipantCount: participantCount,
            CreatedAt: ev.CreatedAt,
            UpdatedAt: ev.UpdatedAt);
    }
}
