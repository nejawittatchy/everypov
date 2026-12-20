using System.Security.Claims;
using System.Text.Json;
using EveryPOV.Application.Abstractions;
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

public static class GoogleDriveEndpoints
{
    private sealed record OAuthStatePayload(Guid UserId, string Nonce, DateTimeOffset ExpiresAt);

    public static IEndpointRouteBuilder MapGoogleDriveEndpoints(this IEndpointRouteBuilder apiV1)
    {
        var group = apiV1.MapGroup("/integrations/google-drive");

        group.MapGet("/", async (
            ClaimsPrincipal principal,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var connection = await db.GoogleDriveConnections
                .Where(c => c.UserId == userId.Value && c.Status != StorageConnectionStatus.Disconnected)
                .OrderByDescending(c => c.UpdatedAt)
                .FirstOrDefaultAsync(ct);

            return Results.Ok(ApiResponse<GoogleDriveConnectionDto?>.Ok(connection?.ToDto()));
        }).RequireAuthorization();

        group.MapPost("/connect", async (
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            IGoogleDriveStorageService driveService,
            ITokenProtector protector,
            IOptions<GoogleDriveOptions> driveOptions) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var user = await userManager.FindByIdAsync(userId.Value.ToString());
            var statePayload = new OAuthStatePayload(
                UserId: userId.Value,
                Nonce: Guid.NewGuid().ToString("N"),
                ExpiresAt: DateTimeOffset.UtcNow.AddMinutes(15));
            var protectedState = protector.Protect(JsonSerializer.Serialize(statePayload));
            var authUrl = driveService.BuildAuthorizationUrl(protectedState, user?.Email);

            return Results.Ok(ApiResponse<GoogleDriveConnectResponse>.Ok(new GoogleDriveConnectResponse(
                AuthorizationUrl: authUrl.ToString(),
                Mode: driveOptions.Value.UseMock ? "mock" : "live")));
        }).RequireAuthorization().RequireCsrf();

        group.MapGet("/callback", async (
            string? code,
            string? state,
            string? error,
            IGoogleDriveStorageService driveService,
            ITokenProtector protector,
            IOptions<AppOptions> appOptions,
            IOptions<GoogleDriveOptions> driveOptions,
            EveryPovDbContext db,
            ILoggerFactory loggerFactory,
            CancellationToken ct) =>
        {
            var webBase = appOptions.Value.WebBaseUrl.TrimEnd('/');
            var logger = loggerFactory.CreateLogger("GoogleDriveOAuth");

            if (!string.IsNullOrWhiteSpace(error))
            {
                return Results.Redirect($"{webBase}/dashboard?drive=error&reason={Uri.EscapeDataString(error)}");
            }

            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state))
            {
                return Results.Redirect($"{webBase}/dashboard?drive=error&reason=missing_params");
            }

            OAuthStatePayload? parsedState;
            try
            {
                var raw = protector.Unprotect(state);
                parsedState = JsonSerializer.Deserialize<OAuthStatePayload>(raw);
            }
            catch
            {
                return Results.Redirect($"{webBase}/dashboard?drive=error&reason=invalid_state");
            }

            if (parsedState is null || parsedState.ExpiresAt < DateTimeOffset.UtcNow)
            {
                return Results.Redirect($"{webBase}/dashboard?drive=error&reason=expired_state");
            }

            try
            {
                var tokenResult = await driveService.ExchangeCodeForTokensAsync(code, ct);
                var existing = await db.GoogleDriveConnections
                    .Where(c => c.UserId == parsedState.UserId)
                    .OrderByDescending(c => c.UpdatedAt)
                    .FirstOrDefaultAsync(ct);

                var refreshToken = tokenResult.RefreshToken;
                if (string.IsNullOrWhiteSpace(refreshToken) && existing is not null && !string.IsNullOrWhiteSpace(existing.EncryptedRefreshToken))
                {
                    refreshToken = protector.Unprotect(existing.EncryptedRefreshToken);
                }

                if (string.IsNullOrWhiteSpace(refreshToken))
                {
                    return Results.Redirect($"{webBase}/dashboard?drive=error&reason=no_refresh_token");
                }

                var rootFolderId = await driveService.EnsureFolderAsync(
                    tokenResult.AccessToken,
                    driveOptions.Value.RootFolderName,
                    parentFolderId: null,
                    ct);

                if (existing is null)
                {
                    existing = new GoogleDriveConnection
                    {
                        Id = Guid.NewGuid(),
                        UserId = parsedState.UserId,
                        ConnectedAt = DateTimeOffset.UtcNow
                    };
                    db.GoogleDriveConnections.Add(existing);
                }

                existing.GoogleAccountEmail = tokenResult.Email;
                existing.GoogleSubjectId = tokenResult.SubjectId;
                existing.EncryptedRefreshToken = protector.Protect(refreshToken);
                existing.RootFolderId = rootFolderId;
                existing.Scopes = tokenResult.Scopes;
                existing.Status = StorageConnectionStatus.Connected;
                existing.LastError = null;
                existing.UpdatedAt = DateTimeOffset.UtcNow;

                db.AuditLogs.Add(new AuditLog
                {
                    ActorUserId = parsedState.UserId,
                    Action = "GOOGLE_DRIVE_CONNECTED",
                    TargetType = "GoogleDriveConnection",
                    TargetId = existing.Id.ToString(),
                    SafeMetadataJson = JsonSerializer.Serialize(new { email = tokenResult.Email, mock = driveOptions.Value.UseMock })
                });

                await db.SaveChangesAsync(ct);
                return Results.Redirect($"{webBase}/dashboard?drive=connected");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Google Drive OAuth callback failed for user {UserId}", parsedState.UserId);
                return Results.Redirect($"{webBase}/dashboard?drive=error&reason=exchange_failed");
            }
        });

        group.MapDelete("/", async (
            ClaimsPrincipal principal,
            IGoogleDriveStorageService driveService,
            ITokenProtector protector,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var connection = await db.GoogleDriveConnections
                .Where(c => c.UserId == userId.Value && c.Status != StorageConnectionStatus.Disconnected)
                .OrderByDescending(c => c.UpdatedAt)
                .FirstOrDefaultAsync(ct);

            if (connection is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("NOT_CONNECTED", "No Google Drive connection found."));
            }

            if (!string.IsNullOrWhiteSpace(connection.EncryptedRefreshToken))
            {
                try
                {
                    await driveService.RevokeTokenAsync(protector.Unprotect(connection.EncryptedRefreshToken), ct);
                }
                catch
                {
                    // Best-effort revocation.
                }
            }

            connection.Status = StorageConnectionStatus.Disconnected;
            connection.EncryptedRefreshToken = string.Empty;
            connection.UpdatedAt = DateTimeOffset.UtcNow;

            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = userId.Value,
                Action = "GOOGLE_DRIVE_DISCONNECTED",
                TargetType = "GoogleDriveConnection",
                TargetId = connection.Id.ToString()
            });
            await db.SaveChangesAsync(ct);

            return Results.Ok(ApiResponse<object>.Ok(new { disconnected = true }));
        }).RequireAuthorization().RequireCsrf();

        return apiV1;
    }
}
