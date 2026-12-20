using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using EveryPOV.Application.Abstractions;
using EveryPOV.Application.Common;
using EveryPOV.Application.Contracts;
using EveryPOV.Application.Options;
using EveryPOV.Domain.Entities;
using EveryPOV.Domain.Enums;
using EveryPOV.Infrastructure.Persistence;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EveryPOV.Api.Endpoints;

public static class EndpointHelpers
{
    public static Guid? GetUserId(this ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var id) ? id : null;
    }

    public static async Task<bool> ValidateCsrfAsync(HttpContext httpContext, IAntiforgery antiforgery)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(httpContext);
            return true;
        }
        catch (AntiforgeryValidationException)
        {
            return false;
        }
    }

    public static RouteHandlerBuilder RequireCsrf(this RouteHandlerBuilder builder)
    {
        return builder.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            if (http.User.Identity?.IsAuthenticated == true)
            {
                var antiforgery = http.RequestServices.GetRequiredService<IAntiforgery>();
                if (!await ValidateCsrfAsync(http, antiforgery))
                {
                    return Results.Json(
                        ApiResponse<object>.Fail("CSRF_INVALID", "Invalid or missing CSRF token."),
                        statusCode: StatusCodes.Status403Forbidden);
                }
            }

            return await next(context);
        });
    }

    public static Dictionary<string, string[]> ToErrorDictionary(this IdentityResult result) =>
        result.Errors
            .GroupBy(e => e.Code)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());

    public static GoogleDriveConnectionDto ToDto(this GoogleDriveConnection connection) =>
        new(
            connection.Id,
            connection.GoogleAccountEmail,
            connection.Status,
            !string.IsNullOrWhiteSpace(connection.RootFolderId),
            connection.LastError,
            connection.ConnectedAt,
            connection.UpdatedAt);
}

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder apiV1)
    {
        var auth = apiV1.MapGroup("/auth").RequireRateLimiting("auth");

        auth.MapPost("/register", async (
            RegisterRequest request,
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IEmailSender emailSender,
            IOptions<AppOptions> appOptions,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
            var displayName = request.DisplayName?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_EMAIL", "A valid email address is required."));
            }

            if (string.IsNullOrWhiteSpace(displayName) || displayName.Length > 120)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_NAME", "Display name must be between 1 and 120 characters."));
            }

            var existing = await userManager.FindByEmailAsync(email);
            if (existing is not null)
            {
                return Results.Conflict(ApiResponse<object>.Fail("EMAIL_EXISTS", "An account with this email address already exists."));
            }

            var user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = email,
                Email = email,
                DisplayName = displayName,
                AccountStatus = AccountStatus.Active,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };

            var createResult = await userManager.CreateAsync(user, request.Password ?? string.Empty);
            if (!createResult.Succeeded)
            {
                return Results.BadRequest(ApiResponse<object>.Fail(
                    "REGISTRATION_FAILED",
                    "Could not create account. Check password requirements.",
                    createResult.ToErrorDictionary()));
            }

            var emailToken = await userManager.GenerateEmailConfirmationTokenAsync(user);
            var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(emailToken));
            var verifyUrl = $"{appOptions.Value.WebBaseUrl.TrimEnd('/')}/verify-email?userId={user.Id}&token={Uri.EscapeDataString(encodedToken)}";
            await emailSender.SendAsync(
                email,
                "Verify your EveryPOV account",
                $"<p>Welcome to EveryPOV, {HtmlEncoder.Default.Encode(displayName)}.</p><p>Verify your email: <a href=\"{HtmlEncoder.Default.Encode(verifyUrl)}\">Verify Email</a></p>",
                ct);

            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = user.Id,
                Action = "USER_REGISTERED",
                TargetType = "User",
                TargetId = user.Id.ToString()
            });
            await db.SaveChangesAsync(ct);

            await signInManager.SignInAsync(user, isPersistent: true);

            return Results.Created(
                "/api/v1/users/me",
                ApiResponse<UserProfileDto>.Ok(new UserProfileDto(
                    user.Id, user.Email!, user.DisplayName, user.EmailConfirmed, user.AccountStatus, user.CreatedAt, null)));
        });

        auth.MapPost("/login", async (
            LoginRequest request,
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
            var user = await userManager.FindByEmailAsync(email);
            if (user is null || user.AccountStatus is AccountStatus.Deleted or AccountStatus.PendingDeletion or AccountStatus.Suspended)
            {
                return Results.Json(
                    ApiResponse<object>.Fail("INVALID_CREDENTIALS", "Invalid email or password."),
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var signIn = await signInManager.PasswordSignInAsync(
                user,
                request.Password ?? string.Empty,
                isPersistent: request.RememberMe,
                lockoutOnFailure: true);

            if (signIn.IsLockedOut)
            {
                return Results.Json(
                    ApiResponse<object>.Fail("ACCOUNT_LOCKED", "Too many failed attempts. Try again later."),
                    statusCode: StatusCodes.Status423Locked);
            }

            if (!signIn.Succeeded)
            {
                return Results.Json(
                    ApiResponse<object>.Fail("INVALID_CREDENTIALS", "Invalid email or password."),
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var drive = await db.GoogleDriveConnections
                .Where(c => c.UserId == user.Id && c.Status != StorageConnectionStatus.Disconnected)
                .OrderByDescending(c => c.UpdatedAt)
                .FirstOrDefaultAsync(ct);

            return Results.Ok(ApiResponse<UserProfileDto>.Ok(new UserProfileDto(
                user.Id, user.Email!, user.DisplayName, user.EmailConfirmed, user.AccountStatus, user.CreatedAt, drive?.ToDto())));
        });

        auth.MapPost("/logout", async (SignInManager<ApplicationUser> signInManager) =>
        {
            await signInManager.SignOutAsync();
            return Results.Ok(ApiResponse<object>.Ok(new { signedOut = true }));
        }).RequireAuthorization().RequireCsrf();

        auth.MapPost("/verify-email", async (
            VerifyEmailRequest request,
            UserManager<ApplicationUser> userManager) =>
        {
            if (!Guid.TryParse(request.UserId, out var userId) || string.IsNullOrWhiteSpace(request.Token))
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_TOKEN", "Invalid verification link."));
            }

            var user = await userManager.FindByIdAsync(userId.ToString());
            if (user is null)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_TOKEN", "Invalid verification link."));
            }

            string decodedToken;
            try
            {
                decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token));
            }
            catch
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_TOKEN", "Invalid verification link."));
            }

            var result = await userManager.ConfirmEmailAsync(user, decodedToken);
            if (!result.Succeeded)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("VERIFICATION_FAILED", "Verification link is invalid or expired.", result.ToErrorDictionary()));
            }

            return Results.Ok(ApiResponse<object>.Ok(new { verified = true }));
        });

        auth.MapPost("/forgot-password", async (
            ForgotPasswordRequest request,
            UserManager<ApplicationUser> userManager,
            IEmailSender emailSender,
            IOptions<AppOptions> appOptions,
            CancellationToken ct) =>
        {
            var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
            var user = await userManager.FindByEmailAsync(email);
            if (user is not null && user.AccountStatus == AccountStatus.Active)
            {
                var token = await userManager.GeneratePasswordResetTokenAsync(user);
                var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
                var resetUrl = $"{appOptions.Value.WebBaseUrl.TrimEnd('/')}/reset-password?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(encoded)}";
                await emailSender.SendAsync(
                    email,
                    "Reset your EveryPOV password",
                    $"<p>Reset your password: <a href=\"{HtmlEncoder.Default.Encode(resetUrl)}\">Reset Password</a></p>",
                    ct);
            }

            // Always return 200 to avoid leaking account existence.
            return Results.Ok(ApiResponse<object>.Ok(new { message = "If an account exists for that email, a reset link has been sent." }));
        });

        auth.MapPost("/reset-password", async (
            ResetPasswordRequest request,
            UserManager<ApplicationUser> userManager) =>
        {
            var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
            var user = await userManager.FindByEmailAsync(email);
            if (user is null)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_TOKEN", "Password reset link is invalid or expired."));
            }

            string decodedToken;
            try
            {
                decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token ?? string.Empty));
            }
            catch
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_TOKEN", "Password reset link is invalid or expired."));
            }

            var result = await userManager.ResetPasswordAsync(user, decodedToken, request.NewPassword ?? string.Empty);
            if (!result.Succeeded)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("RESET_FAILED", "Could not reset password.", result.ToErrorDictionary()));
            }

            return Results.Ok(ApiResponse<object>.Ok(new { reset = true }));
        });

        var users = apiV1.MapGroup("/users").RequireAuthorization();

        users.MapGet("/me", async (
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var user = await userManager.FindByIdAsync(userId.Value.ToString());
            if (user is null) return Results.Unauthorized();

            var drive = await db.GoogleDriveConnections
                .Where(c => c.UserId == user.Id && c.Status != StorageConnectionStatus.Disconnected)
                .OrderByDescending(c => c.UpdatedAt)
                .FirstOrDefaultAsync(ct);

            return Results.Ok(ApiResponse<UserProfileDto>.Ok(new UserProfileDto(
                user.Id, user.Email!, user.DisplayName, user.EmailConfirmed, user.AccountStatus, user.CreatedAt, drive?.ToDto())));
        });

        users.MapPut("/me", async (
            UpdateProfileRequest request,
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var displayName = request.DisplayName?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(displayName) || displayName.Length > 120)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("INVALID_NAME", "Display name must be between 1 and 120 characters."));
            }

            var user = await userManager.FindByIdAsync(userId.Value.ToString());
            if (user is null) return Results.Unauthorized();

            user.DisplayName = displayName;
            user.UpdatedAt = DateTimeOffset.UtcNow;
            var update = await userManager.UpdateAsync(user);
            if (!update.Succeeded)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("UPDATE_FAILED", "Could not update profile.", update.ToErrorDictionary()));
            }

            var drive = await db.GoogleDriveConnections
                .Where(c => c.UserId == user.Id && c.Status != StorageConnectionStatus.Disconnected)
                .OrderByDescending(c => c.UpdatedAt)
                .FirstOrDefaultAsync(ct);

            return Results.Ok(ApiResponse<UserProfileDto>.Ok(new UserProfileDto(
                user.Id, user.Email!, user.DisplayName, user.EmailConfirmed, user.AccountStatus, user.CreatedAt, drive?.ToDto())));
        }).RequireCsrf();

        users.MapDelete("/me", async (
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IGoogleDriveStorageService driveService,
            ITokenProtector protector,
            EveryPovDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var user = await userManager.FindByIdAsync(userId.Value.ToString());
            if (user is null) return Results.Unauthorized();

            var connections = await db.GoogleDriveConnections
                .Where(c => c.UserId == user.Id && c.Status == StorageConnectionStatus.Connected)
                .ToListAsync(ct);

            foreach (var conn in connections)
            {
                try
                {
                    await driveService.RevokeTokenAsync(protector.Unprotect(conn.EncryptedRefreshToken), ct);
                }
                catch
                {
                    // Best-effort token revocation during account deletion.
                }
                conn.Status = StorageConnectionStatus.Disconnected;
                conn.EncryptedRefreshToken = string.Empty;
                conn.UpdatedAt = DateTimeOffset.UtcNow;
            }

            user.AccountStatus = AccountStatus.PendingDeletion;
            user.UpdatedAt = DateTimeOffset.UtcNow;
            await userManager.UpdateAsync(user);

            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = user.Id,
                Action = "USER_DELETION_REQUESTED",
                TargetType = "User",
                TargetId = user.Id.ToString()
            });
            await db.SaveChangesAsync(ct);
            await signInManager.SignOutAsync();

            return Results.Ok(ApiResponse<object>.Ok(new { deletionRequested = true }));
        }).RequireCsrf();

        return apiV1;
    }
}
