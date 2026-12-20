using System.Security.Cryptography;
using System.Text;
using EveryPOV.Domain.Entities;
using EveryPOV.Domain.Enums;
using EveryPOV.Infrastructure.Persistence;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace EveryPOV.Api.Endpoints;

public static class SecurityTokenHelpers
{
    public const string GuestCookiePrefix = "everypov.guest.";

    public static string GenerateOpaqueToken(int byteLength = 32)
    {
        var bytes = RandomNumberGenerator.GetBytes(byteLength);
        return WebEncoders.Base64UrlEncode(bytes);
    }

    public static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexStringLower(bytes);
    }

    public static string GetGuestCookieName(Guid eventId) => $"{GuestCookiePrefix}{eventId:N}";

    /// <summary>
    /// Resolves the caller's active Participant for an event — either via authenticated
    /// organiser ownership or a valid, unrevoked, unexpired event-scoped guest session cookie.
    /// </summary>
    public static async Task<(Participant? Participant, GuestSession? GuestSession, bool IsOrganiser)> ResolveEventAccessAsync(
        HttpContext httpContext,
        EveryPovDbContext db,
        Guid eventId,
        CancellationToken ct)
    {
        var userId = httpContext.User.GetUserId();
        if (userId is not null)
        {
            var ownedEvent = await db.Events
                .AsNoTracking()
                .AnyAsync(e => e.Id == eventId && e.OwnerId == userId.Value && e.Status != EventStatus.Deleted, ct);

            if (ownedEvent)
            {
                var organiser = await db.Participants
                    .FirstOrDefaultAsync(p => p.EventId == eventId && p.UserId == userId.Value && p.Status == ParticipantStatus.Active, ct);
                return (organiser, null, true);
            }
        }

        var cookieName = GetGuestCookieName(eventId);
        if (!httpContext.Request.Cookies.TryGetValue(cookieName, out var rawToken) || string.IsNullOrWhiteSpace(rawToken))
        {
            return (null, null, false);
        }

        var tokenHash = HashToken(rawToken);
        var now = DateTimeOffset.UtcNow;
        var session = await db.GuestSessions
            .Include(s => s.Participant)
            .FirstOrDefaultAsync(
                s => s.EventId == eventId
                     && s.TokenHash == tokenHash
                     && s.RevokedAt == null
                     && s.ExpiresAt > now,
                ct);

        if (session?.Participant is null || session.Participant.Status != ParticipantStatus.Active)
        {
            return (null, null, false);
        }

        return (session.Participant, session, false);
    }
}
