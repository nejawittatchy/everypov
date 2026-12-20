using System.Security.Claims;
using EveryPOV.Application.Common;
using EveryPOV.Application.Contracts;
using EveryPOV.Application.Options;
using EveryPOV.Domain.Entities;
using EveryPOV.Domain.Enums;
using EveryPOV.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EveryPOV.Api.Endpoints;

public static class ParticipantEndpoints
{
    private static readonly PasswordHasher<Event> EventPasswordHasher = new();

    public static IEndpointRouteBuilder MapParticipantEndpoints(this IEndpointRouteBuilder apiV1)
    {
        var events = apiV1.MapGroup("/events");

        events.MapPost("/by-code/{eventCode}/join", async (
            string eventCode,
            JoinEventRequest request,
            HttpContext httpContext,
            IHostEnvironment env,
            IOptions<AppOptions> appOptions,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var normalized = eventCode.Trim().ToUpperInvariant();
            var ev = await db.Events
                .Include(e => e.Permissions)
                .Include(e => e.StorageConnection)
                .FirstOrDefaultAsync(e => e.AccessCode == normalized && e.Status != EventStatus.Deleted && e.Status != EventStatus.DeletionPending, ct);

            if (ev is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found or no longer available."));
            }

            return await JoinEventInternalAsync(ev, request, httpContext, env, appOptions.Value, db, ct);
        }).RequireRateLimiting("guest-join");

        events.MapPost("/{eventId:guid}/join", async (
            Guid eventId,
            JoinEventRequest request,
            HttpContext httpContext,
            IHostEnvironment env,
            IOptions<AppOptions> appOptions,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var ev = await db.Events
                .Include(e => e.Permissions)
                .Include(e => e.StorageConnection)
                .FirstOrDefaultAsync(e => e.Id == eventId && e.Status != EventStatus.Deleted && e.Status != EventStatus.DeletionPending, ct);

            if (ev is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found or no longer available."));
            }

            return await JoinEventInternalAsync(ev, request, httpContext, env, appOptions.Value, db, ct);
        }).RequireRateLimiting("guest-join");

        events.MapGet("/by-code/{eventCode}/guest-session", async (
            string eventCode,
            HttpContext httpContext,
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
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found."));
            }

            var (participant, guestSession, isOrganiser) = await SecurityTokenHelpers.ResolveEventAccessAsync(httpContext, db, ev.Id, ct);
            if (participant is null)
            {
                return Results.Ok(ApiResponse<GuestSessionDto?>.Ok(null));
            }

            var perms = ev.Permissions ?? new EventPermissions();
            var driveReady = ev.StorageConnection is { Status: StorageConnectionStatus.Connected } && !string.IsNullOrWhiteSpace(ev.DriveFolderId);
            var acceptsNow = ev.Status == EventStatus.Active && perms.AllowUploads && driveReady && ev.UploadEndsAt > DateTimeOffset.UtcNow;

            return Results.Ok(ApiResponse<GuestSessionDto>.Ok(new GuestSessionDto(
                EventId: ev.Id,
                AccessCode: ev.AccessCode,
                ParticipantId: participant.Id,
                DisplayName: participant.DisplayName,
                Role: isOrganiser ? ParticipantRole.Organiser : participant.Role,
                ExpiresAt: guestSession?.ExpiresAt ?? DateTimeOffset.UtcNow.AddDays(7),
                Permissions: ToPermissionsDto(perms),
                AcceptsContributionsNow: acceptsNow)));
        });

        events.MapPost("/{eventId:guid}/guest-session/leave", async (
            Guid eventId,
            HttpContext httpContext,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var (_, guestSession, _) = await SecurityTokenHelpers.ResolveEventAccessAsync(httpContext, db, eventId, ct);
            if (guestSession is not null)
            {
                guestSession.RevokedAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(ct);
            }

            httpContext.Response.Cookies.Delete(SecurityTokenHelpers.GetGuestCookieName(eventId));
            return Results.Ok(ApiResponse<object>.Ok(new { left = true }));
        });

        events.MapGet("/{eventId:guid}/participants", async (
            Guid eventId,
            ClaimsPrincipal principal,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var ownsEvent = await db.Events.AnyAsync(
                e => e.Id == eventId && e.OwnerId == userId.Value && e.Status != EventStatus.Deleted, ct);
            if (!ownsEvent)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found."));
            }

            var participants = await db.Participants
                .AsNoTracking()
                .Where(p => p.EventId == eventId)
                .OrderByDescending(p => p.Role == ParticipantRole.Organiser)
                .ThenByDescending(p => p.JoinedAt)
                .Select(p => new ParticipantSummaryDto(
                    p.Id,
                    p.DisplayName,
                    p.Role,
                    p.Status,
                    p.Photos.Count(ph => ph.Status != PhotoStatus.Deleted),
                    p.JoinedAt))
                .ToListAsync(ct);

            return Results.Ok(ApiResponse<IReadOnlyList<ParticipantSummaryDto>>.Ok(participants));
        }).RequireAuthorization();

        events.MapDelete("/{eventId:guid}/participants/{participantId:guid}", async (
            Guid eventId,
            Guid participantId,
            ClaimsPrincipal principal,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var ownsEvent = await db.Events.AnyAsync(
                e => e.Id == eventId && e.OwnerId == userId.Value && e.Status != EventStatus.Deleted, ct);
            if (!ownsEvent)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found."));
            }

            var participant = await db.Participants
                .Include(p => p.GuestSession)
                .FirstOrDefaultAsync(p => p.EventId == eventId && p.Id == participantId, ct);

            if (participant is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("PARTICIPANT_NOT_FOUND", "Participant not found."));
            }

            if (participant.Role == ParticipantRole.Organiser)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("CANNOT_REMOVE_ORGANISER", "The event organiser cannot be removed."));
            }

            participant.Status = ParticipantStatus.Removed;
            if (participant.GuestSession is not null)
            {
                participant.GuestSession.RevokedAt = DateTimeOffset.UtcNow;
            }

            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = userId.Value,
                EventId = eventId,
                Action = "PARTICIPANT_REMOVED",
                TargetType = "Participant",
                TargetId = participant.Id.ToString()
            });
            await db.SaveChangesAsync(ct);

            return Results.Ok(ApiResponse<object>.Ok(new { removed = true }));
        }).RequireAuthorization().RequireCsrf();

        return apiV1;
    }

    private static async Task<IResult> JoinEventInternalAsync(
        Event ev,
        JoinEventRequest request,
        HttpContext httpContext,
        IHostEnvironment env,
        AppOptions appOptions,
        EveryPovDbContext db,
        CancellationToken ct)
    {
        if (!request.ConsentAccepted)
        {
            return Results.BadRequest(ApiResponse<object>.Fail(
                "CONSENT_REQUIRED",
                "You must accept the participation and privacy conditions to enter this event."));
        }

        if (ev.Status is EventStatus.Archived)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("EVENT_ARCHIVED", "This event is archived and no longer accepts guest check-ins."));
        }

        var perms = ev.Permissions ?? new EventPermissions();
        var displayName = string.IsNullOrWhiteSpace(request.DisplayName) ? null : request.DisplayName.Trim();
        if (displayName is { Length: > 120 })
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_NAME", "Display name must be 120 characters or fewer."));
        }

        if (perms.RequireDisplayName && displayName is null)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("NAME_REQUIRED", "Please enter your display name to join this event."));
        }

        if (!string.IsNullOrEmpty(ev.PasswordHash))
        {
            var verify = EventPasswordHasher.VerifyHashedPassword(ev, ev.PasswordHash, request.Password ?? string.Empty);
            if (verify == PasswordVerificationResult.Failed)
            {
                return Results.Json(
                    ApiResponse<object>.Fail("INVALID_EVENT_PASSWORD", "Incorrect event password."),
                    statusCode: StatusCodes.Status401Unauthorized);
            }
        }

        Invitation? consumedInvitation = null;
        if (ev.Visibility == EventVisibility.Private || !string.IsNullOrWhiteSpace(request.InvitationToken))
        {
            var rawInvite = request.InvitationToken?.Trim();
            if (string.IsNullOrWhiteSpace(rawInvite))
            {
                return Results.Json(
                    ApiResponse<object>.Fail("INVITATION_REQUIRED", "An invitation link or token is required for this private event."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var inviteHash = SecurityTokenHelpers.HashToken(rawInvite);
            var invitation = await db.Invitations
                .FirstOrDefaultAsync(i => i.EventId == ev.Id && i.TokenHash == inviteHash, ct);

            if (invitation is null || invitation.Status != InvitationStatus.Active)
            {
                return Results.Json(
                    ApiResponse<object>.Fail("INVITATION_INVALID", "This invitation is invalid or has been revoked."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            if (invitation.ExpiresAt.HasValue && invitation.ExpiresAt.Value <= DateTimeOffset.UtcNow)
            {
                invitation.Status = InvitationStatus.Expired;
                await db.SaveChangesAsync(ct);
                return Results.Json(
                    ApiResponse<object>.Fail("INVITATION_EXPIRED", "This invitation has expired."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            if (invitation.MaxUses.HasValue && invitation.UsageCount >= invitation.MaxUses.Value)
            {
                invitation.Status = InvitationStatus.Exhausted;
                await db.SaveChangesAsync(ct);
                return Results.Json(
                    ApiResponse<object>.Fail("INVITATION_EXHAUSTED", "This invitation has reached its maximum number of uses."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            consumedInvitation = invitation;
        }

        var now = DateTimeOffset.UtcNow;
        var rawGuestToken = SecurityTokenHelpers.GenerateOpaqueToken(32);
        var expiresAt = now.AddHours(Math.Max(1, appOptions.GuestSessionLifetimeHours));

        var guestSession = new GuestSession
        {
            Id = Guid.NewGuid(),
            EventId = ev.Id,
            TokenHash = SecurityTokenHelpers.HashToken(rawGuestToken),
            DisplayName = displayName,
            ConsentAcceptedAt = now,
            ExpiresAt = expiresAt,
            CreatedAt = now
        };

        var participant = new Participant
        {
            Id = Guid.NewGuid(),
            EventId = ev.Id,
            GuestSessionId = guestSession.Id,
            DisplayName = displayName,
            Role = ParticipantRole.Guest,
            Status = ParticipantStatus.Active,
            JoinedAt = now
        };

        if (consumedInvitation is not null)
        {
            consumedInvitation.UsageCount += 1;
            if (consumedInvitation.MaxUses.HasValue && consumedInvitation.UsageCount >= consumedInvitation.MaxUses.Value)
            {
                consumedInvitation.Status = InvitationStatus.Exhausted;
            }
        }

        db.GuestSessions.Add(guestSession);
        db.Participants.Add(participant);
        db.EventAccessLogs.Add(new EventAccessLog
        {
            EventId = ev.Id,
            ParticipantId = participant.Id,
            Action = "GUEST_JOINED",
            Timestamp = now
        });

        await db.SaveChangesAsync(ct);

        httpContext.Response.Cookies.Append(
            SecurityTokenHelpers.GetGuestCookieName(ev.Id),
            rawGuestToken,
            new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = !env.IsDevelopment(),
                Expires = expiresAt,
                Path = "/"
            });

        var driveReady = ev.StorageConnection is { Status: StorageConnectionStatus.Connected } && !string.IsNullOrWhiteSpace(ev.DriveFolderId);
        var acceptsNow = ev.Status == EventStatus.Active && perms.AllowUploads && driveReady && ev.UploadEndsAt > now;

        return Results.Ok(ApiResponse<GuestSessionDto>.Ok(new GuestSessionDto(
            EventId: ev.Id,
            AccessCode: ev.AccessCode,
            ParticipantId: participant.Id,
            DisplayName: participant.DisplayName,
            Role: ParticipantRole.Guest,
            ExpiresAt: expiresAt,
            Permissions: ToPermissionsDto(perms),
            AcceptsContributionsNow: acceptsNow)));
    }

    private static EventPermissionsDto ToPermissionsDto(EventPermissions perms) =>
        new(
            perms.AllowUploads,
            perms.AllowGalleryViewing,
            perms.AllowDownloads,
            perms.AllowAnonymousDisplay,
            perms.RequireApproval,
            perms.AllowMultipleUploads,
            perms.RequireDisplayName);
}
