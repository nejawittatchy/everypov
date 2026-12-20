using System.Security.Claims;
using EveryPOV.Application.Common;
using EveryPOV.Application.Contracts;
using EveryPOV.Domain.Entities;
using EveryPOV.Domain.Enums;
using EveryPOV.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EveryPOV.Api.Endpoints;

public static class ModerationAndAdminEndpoints
{
    public static IEndpointRouteBuilder MapModerationAndAdminEndpoints(this IEndpointRouteBuilder apiV1)
    {
        // Guest / organiser reporting & organiser moderation
        var events = apiV1.MapGroup("/events/{eventId:guid}");

        events.MapPost("/photos/{photoId:guid}/report", async (
            Guid eventId,
            Guid photoId,
            CreateReportRequest request,
            HttpContext httpContext,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var (participant, _, _) = await SecurityTokenHelpers.ResolveEventAccessAsync(httpContext, db, eventId, ct);
            if (participant is null)
            {
                return Results.Unauthorized();
            }

            var reason = request.Reason?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(reason) || reason.Length > 120)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_REASON", "Please provide a brief reason for reporting."));
            }

            var photoExists = await db.Photos.AnyAsync(p => p.Id == photoId && p.EventId == eventId && p.Status != PhotoStatus.Deleted, ct);
            if (!photoExists)
            {
                return Results.NotFound(ApiResponse<object>.Fail("PHOTO_NOT_FOUND", "Photo not found."));
            }

            var report = new Report
            {
                Id = Guid.NewGuid(),
                EventId = eventId,
                PhotoId = photoId,
                ReporterParticipantId = participant.Id,
                Reason = reason,
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                Status = ReportStatus.Open,
                CreatedAt = DateTimeOffset.UtcNow
            };

            db.Reports.Add(report);
            await db.SaveChangesAsync(ct);

            return Results.Created(
                $"/api/v1/events/{eventId}/reports",
                ApiResponse<object>.Ok(new { id = report.Id, status = report.Status }));
        }).RequireRateLimiting("guest-join");

        events.MapGet("/reports", async (
            Guid eventId,
            ClaimsPrincipal principal,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var ownsEvent = await db.Events.AnyAsync(e => e.Id == eventId && e.OwnerId == userId.Value && e.Status != EventStatus.Deleted, ct);
            if (!ownsEvent)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found."));
            }

            var reports = await db.Reports
                .AsNoTracking()
                .Include(r => r.Event)
                .Include(r => r.Photo)
                .Where(r => r.EventId == eventId)
                .OrderByDescending(r => r.Status == ReportStatus.Open)
                .ThenByDescending(r => r.CreatedAt)
                .Select(r => new ReportSummaryDto(
                    r.Id,
                    r.EventId,
                    r.Event.Name,
                    r.PhotoId,
                    r.Photo != null ? r.Photo.OriginalFileName : null,
                    r.Reason,
                    r.Description,
                    r.Status,
                    r.ResolutionNote,
                    r.CreatedAt,
                    r.ResolvedAt))
                .ToListAsync(ct);

            return Results.Ok(ApiResponse<IReadOnlyList<ReportSummaryDto>>.Ok(reports));
        }).RequireAuthorization();

        events.MapPost("/reports/{reportId:guid}/resolve", async (
            Guid eventId,
            Guid reportId,
            ResolveReportRequest request,
            ClaimsPrincipal principal,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var report = await db.Reports
                .Include(r => r.Event)
                .Include(r => r.Photo)
                .FirstOrDefaultAsync(r => r.Id == reportId && r.EventId == eventId && r.Event.OwnerId == userId.Value, ct);

            if (report is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("REPORT_NOT_FOUND", "Report not found."));
            }

            await ApplyReportResolutionAsync(report, request, userId.Value, db, ct);
            return Results.Ok(ApiResponse<object>.Ok(new { resolved = true, status = report.Status }));
        }).RequireAuthorization().RequireCsrf();

        // Platform Administration (RBAC Admin role)
        var admin = apiV1.MapGroup("/admin")
            .RequireAuthorization(policy => policy.RequireRole("Admin"));

        admin.MapGet("/dashboard", async (EveryPovDbContext db, CancellationToken ct) =>
        {
            var dto = new AdminDashboardDto(
                TotalUsers: await db.Users.CountAsync(ct),
                SuspendedUsers: await db.Users.CountAsync(u => u.AccountStatus == AccountStatus.Suspended, ct),
                TotalEvents: await db.Events.CountAsync(e => e.Status != EventStatus.Deleted, ct),
                ActiveEvents: await db.Events.CountAsync(e => e.Status == EventStatus.Active, ct),
                ClosedEvents: await db.Events.CountAsync(e => e.Status == EventStatus.Closed, ct),
                TotalPhotos: await db.Photos.CountAsync(p => p.Status != PhotoStatus.Deleted, ct),
                ReadyPhotos: await db.Photos.CountAsync(p => p.Status == PhotoStatus.Ready, ct),
                FailedOrDeadLetterJobs: await db.PhotoProcessingJobs.CountAsync(j => j.Status == JobStatus.Failed || j.Status == JobStatus.DeadLetter, ct),
                OpenReports: await db.Reports.CountAsync(r => r.Status == ReportStatus.Open || r.Status == ReportStatus.UnderReview, ct),
                TotalStorageBytes: await db.Photos.Where(p => p.Status != PhotoStatus.Deleted).SumAsync(p => (long?)p.FileSize, ct) ?? 0L);

            return Results.Ok(ApiResponse<AdminDashboardDto>.Ok(dto));
        });

        admin.MapGet("/users", async (EveryPovDbContext db, CancellationToken ct) =>
        {
            var users = await db.Users
                .AsNoTracking()
                .OrderByDescending(u => u.CreatedAt)
                .Take(100)
                .Select(u => new AdminUserSummaryDto(
                    u.Id,
                    u.Email ?? string.Empty,
                    u.DisplayName,
                    u.EmailConfirmed,
                    u.AccountStatus,
                    db.Events.Count(e => e.OwnerId == u.Id && e.Status != EventStatus.Deleted),
                    u.CreatedAt))
                .ToListAsync(ct);

            return Results.Ok(ApiResponse<IReadOnlyList<AdminUserSummaryDto>>.Ok(users));
        });

        admin.MapGet("/events", async (EveryPovDbContext db, CancellationToken ct) =>
        {
            var eventsList = await db.Events
                .AsNoTracking()
                .Include(e => e.StorageConnection)
                .Where(e => e.Status != EventStatus.Deleted)
                .OrderByDescending(e => e.CreatedAt)
                .Take(100)
                .Select(e => new AdminEventSummaryDto(
                    e.Id,
                    e.Name,
                    e.AccessCode,
                    e.Status,
                    e.Visibility,
                    e.StorageConnection != null && e.StorageConnection.Status == StorageConnectionStatus.Connected,
                    e.Photos.Count(p => p.Status != PhotoStatus.Deleted),
                    e.Photos.Where(p => p.Status != PhotoStatus.Deleted).Sum(p => (long?)p.FileSize) ?? 0L,
                    e.CreatedAt))
                .ToListAsync(ct);

            return Results.Ok(ApiResponse<IReadOnlyList<AdminEventSummaryDto>>.Ok(eventsList));
        });

        admin.MapGet("/reports", async (EveryPovDbContext db, CancellationToken ct) =>
        {
            var reports = await db.Reports
                .AsNoTracking()
                .Include(r => r.Event)
                .Include(r => r.Photo)
                .OrderByDescending(r => r.Status == ReportStatus.Open)
                .ThenByDescending(r => r.CreatedAt)
                .Take(100)
                .Select(r => new ReportSummaryDto(
                    r.Id,
                    r.EventId,
                    r.Event.Name,
                    r.PhotoId,
                    r.Photo != null ? r.Photo.OriginalFileName : null,
                    r.Reason,
                    r.Description,
                    r.Status,
                    r.ResolutionNote,
                    r.CreatedAt,
                    r.ResolvedAt))
                .ToListAsync(ct);

            return Results.Ok(ApiResponse<IReadOnlyList<ReportSummaryDto>>.Ok(reports));
        });

        admin.MapPost("/reports/{reportId:guid}/resolve", async (
            Guid reportId,
            ResolveReportRequest request,
            ClaimsPrincipal principal,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var report = await db.Reports
                .Include(r => r.Photo)
                .FirstOrDefaultAsync(r => r.Id == reportId, ct);

            if (report is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("REPORT_NOT_FOUND", "Report not found."));
            }

            await ApplyReportResolutionAsync(report, request, userId.Value, db, ct);
            return Results.Ok(ApiResponse<object>.Ok(new { resolved = true, status = report.Status }));
        }).RequireCsrf();

        admin.MapPost("/photos/{photoId:guid}/remove", async (
            Guid photoId,
            ClaimsPrincipal principal,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var photo = await db.Photos.FirstOrDefaultAsync(p => p.Id == photoId && p.Status != PhotoStatus.Deleted, ct);
            if (photo is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("PHOTO_NOT_FOUND", "Photo not found."));
            }

            QueuePhotoRemoval(photo, db);
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = userId.Value,
                EventId = photo.EventId,
                Action = "ADMIN_PHOTO_REMOVED",
                TargetType = "Photo",
                TargetId = photo.Id.ToString()
            });
            await db.SaveChangesAsync(ct);

            return Results.Ok(ApiResponse<object>.Ok(new { removed = true }));
        }).RequireCsrf();

        return apiV1;
    }

    private static async Task ApplyReportResolutionAsync(
        Report report,
        ResolveReportRequest request,
        Guid actorUserId,
        EveryPovDbContext db,
        CancellationToken ct)
    {
        report.Status = request.Status;
        report.ResolutionNote = string.IsNullOrWhiteSpace(request.ResolutionNote) ? null : request.ResolutionNote.Trim();
        report.ResolvedAt = DateTimeOffset.UtcNow;

        if (request.RemovePhoto && report.Photo is { Status: not PhotoStatus.Deleted })
        {
            QueuePhotoRemoval(report.Photo, db);
        }

        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = actorUserId,
            EventId = report.EventId,
            Action = request.RemovePhoto ? "REPORT_RESOLVED_PHOTO_REMOVED" : "REPORT_RESOLVED",
            TargetType = "Report",
            TargetId = report.Id.ToString()
        });

        await db.SaveChangesAsync(ct);
    }

    private static void QueuePhotoRemoval(Photo photo, EveryPovDbContext db)
    {
        photo.Status = PhotoStatus.Deleted;
        photo.DeletedAt = DateTimeOffset.UtcNow;
        photo.StatusReason = "Removed by moderation.";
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
    }
}
