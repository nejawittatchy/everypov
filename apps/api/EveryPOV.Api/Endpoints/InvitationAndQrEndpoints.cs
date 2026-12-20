using System.Security.Claims;
using EveryPOV.Application.Abstractions;
using EveryPOV.Application.Common;
using EveryPOV.Application.Contracts;
using EveryPOV.Application.Options;
using EveryPOV.Domain.Entities;
using EveryPOV.Domain.Enums;
using EveryPOV.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EveryPOV.Api.Endpoints;

public static class InvitationAndQrEndpoints
{
    public static IEndpointRouteBuilder MapInvitationAndQrEndpoints(this IEndpointRouteBuilder apiV1)
    {
        var events = apiV1.MapGroup("/events");

        // QR Code generation (encodes ONLY public event URL — never credentials or invite tokens)
        events.MapGet("/{eventId:guid}/qr", async (
            Guid eventId,
            string? format,
            bool? download,
            ClaimsPrincipal principal,
            IQrCodeService qrCodeService,
            IOptions<AppOptions> appOptions,
            EveryPovDbContext db,
            HttpResponse response,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var ev = await db.Events
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == eventId && e.OwnerId == userId.Value && e.Status != EventStatus.Deleted, ct);

            if (ev is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found."));
            }

            var shareUrl = $"{appOptions.Value.WebBaseUrl.TrimEnd('/')}/e/{ev.AccessCode}";
            var normalizedFormat = (format ?? "png").Trim().ToLowerInvariant();

            if (normalizedFormat == "svg")
            {
                if (download == true)
                {
                    response.Headers.ContentDisposition = $"attachment; filename=\"everypov-{ev.AccessCode}.svg\"";
                }
                response.Headers.CacheControl = "private, max-age=300";
                var svg = qrCodeService.GenerateSvg(shareUrl, pixelsPerModule: 10);
                return Results.Content(svg, "image/svg+xml; charset=utf-8");
            }

            if (download == true)
            {
                response.Headers.ContentDisposition = $"attachment; filename=\"everypov-{ev.AccessCode}.png\"";
            }
            response.Headers.CacheControl = "private, max-age=300";
            var png = qrCodeService.GeneratePng(shareUrl, pixelsPerModule: 12);
            return Results.File(png, "image/png");
        }).RequireAuthorization();

        // Invitations CRUD
        events.MapPost("/{eventId:guid}/invitations", async (
            Guid eventId,
            CreateInvitationRequest request,
            ClaimsPrincipal principal,
            IOptions<AppOptions> appOptions,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var ev = await db.Events
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == eventId && e.OwnerId == userId.Value && e.Status != EventStatus.Deleted, ct);

            if (ev is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("EVENT_NOT_FOUND", "Event not found."));
            }

            if (request.MaxUses.HasValue && request.MaxUses.Value <= 0)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_MAX_USES", "Max uses must be greater than zero."));
            }

            if (request.ExpiresAt.HasValue && request.ExpiresAt.Value <= DateTimeOffset.UtcNow)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_EXPIRY", "Expiration date must be in the future."));
            }

            var rawToken = SecurityTokenHelpers.GenerateOpaqueToken(24);
            var invitation = new Invitation
            {
                Id = Guid.NewGuid(),
                EventId = ev.Id,
                TokenHash = SecurityTokenHelpers.HashToken(rawToken),
                ExpiresAt = request.ExpiresAt?.ToUniversalTime(),
                MaxUses = request.MaxUses,
                UsageCount = 0,
                Status = InvitationStatus.Active,
                CreatedAt = DateTimeOffset.UtcNow
            };

            db.Invitations.Add(invitation);
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = userId.Value,
                EventId = ev.Id,
                Action = "INVITATION_CREATED",
                TargetType = "Invitation",
                TargetId = invitation.Id.ToString()
            });
            await db.SaveChangesAsync(ct);

            var inviteUrl = $"{appOptions.Value.WebBaseUrl.TrimEnd('/')}/e/{ev.AccessCode}?invite={Uri.EscapeDataString(rawToken)}";
            return Results.Created(
                $"/api/v1/events/{ev.Id}/invitations",
                ApiResponse<CreatedInvitationDto>.Ok(new CreatedInvitationDto(
                    invitation.Id,
                    inviteUrl,
                    rawToken,
                    invitation.ExpiresAt,
                    invitation.MaxUses,
                    invitation.Status,
                    invitation.CreatedAt)));
        }).RequireAuthorization().RequireCsrf();

        events.MapGet("/{eventId:guid}/invitations", async (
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

            var now = DateTimeOffset.UtcNow;
            var items = await db.Invitations
                .AsNoTracking()
                .Where(i => i.EventId == eventId)
                .OrderByDescending(i => i.CreatedAt)
                .Select(i => new InvitationSummaryDto(
                    i.Id,
                    i.ExpiresAt,
                    i.MaxUses,
                    i.UsageCount,
                    i.Status == InvitationStatus.Active && i.ExpiresAt.HasValue && i.ExpiresAt.Value <= now
                        ? InvitationStatus.Expired
                        : i.Status,
                    i.CreatedAt))
                .ToListAsync(ct);

            return Results.Ok(ApiResponse<IReadOnlyList<InvitationSummaryDto>>.Ok(items));
        }).RequireAuthorization();

        events.MapDelete("/{eventId:guid}/invitations/{invitationId:guid}", async (
            Guid eventId,
            Guid invitationId,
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

            var invitation = await db.Invitations
                .FirstOrDefaultAsync(i => i.EventId == eventId && i.Id == invitationId, ct);

            if (invitation is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("INVITATION_NOT_FOUND", "Invitation not found."));
            }

            invitation.Status = InvitationStatus.Revoked;
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = userId.Value,
                EventId = eventId,
                Action = "INVITATION_REVOKED",
                TargetType = "Invitation",
                TargetId = invitation.Id.ToString()
            });
            await db.SaveChangesAsync(ct);

            return Results.Ok(ApiResponse<object>.Ok(new { revoked = true }));
        }).RequireAuthorization().RequireCsrf();

        apiV1.MapPost("/invitations/{token}/validate", async (
            string token,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var tokenHash = SecurityTokenHelpers.HashToken(token.Trim());
            var invitation = await db.Invitations
                .AsNoTracking()
                .Include(i => i.Event)
                .FirstOrDefaultAsync(i => i.TokenHash == tokenHash, ct);

            if (invitation is null || invitation.Event.Status is EventStatus.Deleted or EventStatus.DeletionPending)
            {
                return Results.Ok(ApiResponse<ValidateInvitationResultDto>.Ok(
                    new ValidateInvitationResultDto(false, "Invitation not found.", null, null)));
            }

            if (invitation.Status != InvitationStatus.Active)
            {
                return Results.Ok(ApiResponse<ValidateInvitationResultDto>.Ok(
                    new ValidateInvitationResultDto(false, $"Invitation is {invitation.Status.ToString().ToLowerInvariant()}.", null, null)));
            }

            if (invitation.ExpiresAt.HasValue && invitation.ExpiresAt.Value <= DateTimeOffset.UtcNow)
            {
                return Results.Ok(ApiResponse<ValidateInvitationResultDto>.Ok(
                    new ValidateInvitationResultDto(false, "Invitation has expired.", null, null)));
            }

            if (invitation.MaxUses.HasValue && invitation.UsageCount >= invitation.MaxUses.Value)
            {
                return Results.Ok(ApiResponse<ValidateInvitationResultDto>.Ok(
                    new ValidateInvitationResultDto(false, "Invitation usage limit has been reached.", null, null)));
            }

            return Results.Ok(ApiResponse<ValidateInvitationResultDto>.Ok(
                new ValidateInvitationResultDto(true, null, invitation.Event.AccessCode, invitation.Event.Name)));
        }).RequireRateLimiting("guest-join");

        return apiV1;
    }
}
