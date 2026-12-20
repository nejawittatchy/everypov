using EveryPOV.Domain.Enums;

namespace EveryPOV.Application.Contracts;

// Auth & Users
public sealed record RegisterRequest(string Email, string Password, string DisplayName);
public sealed record LoginRequest(string Email, string Password, bool RememberMe = true);
public sealed record VerifyEmailRequest(string UserId, string Token);
public sealed record ForgotPasswordRequest(string Email);
public sealed record ResetPasswordRequest(string Email, string Token, string NewPassword);
public sealed record UpdateProfileRequest(string DisplayName);

public sealed record UserProfileDto(
    Guid Id,
    string Email,
    string DisplayName,
    bool IsEmailVerified,
    AccountStatus AccountStatus,
    DateTimeOffset CreatedAt,
    GoogleDriveConnectionDto? GoogleDrive
);

// Google Drive OAuth Integration
public sealed record GoogleDriveConnectionDto(
    Guid Id,
    string GoogleAccountEmail,
    StorageConnectionStatus Status,
    bool HasRootFolder,
    string? LastError,
    DateTimeOffset ConnectedAt,
    DateTimeOffset UpdatedAt
);

public sealed record GoogleDriveConnectResponse(
    string AuthorizationUrl,
    string Mode
);

// Events & Permissions
public sealed record EventPermissionsDto(
    bool AllowUploads,
    bool AllowGalleryViewing,
    bool AllowDownloads,
    bool AllowAnonymousDisplay,
    bool RequireApproval,
    bool AllowMultipleUploads,
    bool RequireDisplayName
);

public sealed record CreateEventRequest(
    string Name,
    string? Description,
    DateTimeOffset EventDate,
    string? TimeZoneId,
    string? Location,
    EventVisibility Visibility,
    DateTimeOffset UploadEndsAt,
    string? Password,
    bool ActivateImmediately,
    EventPermissionsDto? Permissions
);

public sealed record UpdateEventRequest(
    string Name,
    string? Description,
    DateTimeOffset EventDate,
    string TimeZoneId,
    string? Location,
    EventVisibility Visibility,
    DateTimeOffset UploadEndsAt,
    bool ClearPassword,
    string? NewPassword,
    EventPermissionsDto Permissions
);

public sealed record EventSummaryDto(
    Guid Id,
    string Name,
    string AccessCode,
    string ShareUrl,
    DateTimeOffset EventDate,
    string TimeZoneId,
    string? Location,
    EventVisibility Visibility,
    EventStatus Status,
    DateTimeOffset UploadEndsAt,
    bool HasPassword,
    bool DriveConnected,
    int PhotoCount,
    int ParticipantCount,
    DateTimeOffset CreatedAt
);

public sealed record EventDetailDto(
    Guid Id,
    string Name,
    string? Description,
    string AccessCode,
    string ShareUrl,
    DateTimeOffset EventDate,
    string TimeZoneId,
    string? Location,
    EventVisibility Visibility,
    EventStatus Status,
    DateTimeOffset UploadEndsAt,
    bool HasPassword,
    StorageProviderType StorageProvider,
    bool DriveConnected,
    string? DriveAccountEmail,
    bool HasDriveFolder,
    EventPermissionsDto Permissions,
    int PhotoCount,
    int ParticipantCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);

public sealed record PublicEventInfoDto(
    string AccessCode,
    string Name,
    string? Description,
    DateTimeOffset EventDate,
    string TimeZoneId,
    string? Location,
    EventStatus Status,
    EventVisibility Visibility,
    DateTimeOffset UploadEndsAt,
    bool RequiresPassword,
    bool RequiresDisplayName,
    bool AllowsUploads,
    bool AllowsGalleryViewing,
    bool AllowsDownloads,
    bool AcceptsContributionsNow
);
