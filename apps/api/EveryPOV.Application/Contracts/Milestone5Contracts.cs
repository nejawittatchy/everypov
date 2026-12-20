using EveryPOV.Domain.Enums;

namespace EveryPOV.Application.Contracts;

public sealed record GalleryPhotoDto(
    Guid Id,
    string ThumbnailUrl,
    string OriginalFileName,
    int? Width,
    int? Height,
    string? ContributorName,
    bool CanDownload,
    bool CanDelete,
    DateTimeOffset UploadedAt
);

public sealed record CreateReportRequest(
    string Reason,
    string? Description
);

public sealed record ResolveReportRequest(
    ReportStatus Status,
    string? ResolutionNote,
    bool RemovePhoto
);

public sealed record ReportSummaryDto(
    Guid Id,
    Guid EventId,
    string EventName,
    Guid? PhotoId,
    string? PhotoFileName,
    string Reason,
    string? Description,
    ReportStatus Status,
    string? ResolutionNote,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt
);

public sealed record AdminDashboardDto(
    int TotalUsers,
    int SuspendedUsers,
    int TotalEvents,
    int ActiveEvents,
    int ClosedEvents,
    int TotalPhotos,
    int ReadyPhotos,
    int FailedOrDeadLetterJobs,
    int OpenReports,
    long TotalStorageBytes
);

public sealed record AdminUserSummaryDto(
    Guid Id,
    string Email,
    string DisplayName,
    bool IsEmailVerified,
    AccountStatus AccountStatus,
    int EventCount,
    DateTimeOffset CreatedAt
);

public sealed record AdminEventSummaryDto(
    Guid Id,
    string Name,
    string AccessCode,
    EventStatus Status,
    EventVisibility Visibility,
    bool DriveConnected,
    int PhotoCount,
    long StorageBytes,
    DateTimeOffset CreatedAt
);
