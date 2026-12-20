using EveryPOV.Domain.Enums;

namespace EveryPOV.Application.Contracts;

public sealed record CreateUploadSessionRequest(
    string FileName,
    string ContentType,
    long FileSizeBytes,
    string? IdempotencyKey
);

public sealed record UploadSessionResponse(
    Guid PhotoId,
    PhotoStatus Status,
    bool AlreadyUploaded,
    string? UploadUrl,
    string? UploadMethod,
    IReadOnlyDictionary<string, string>? RequiredHeaders,
    DateTimeOffset? ExpiresAt
);

public sealed record CompleteUploadRequest(
    string DriveFileId
);

public sealed record PhotoStatusDto(
    Guid Id,
    Guid EventId,
    Guid ParticipantId,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes,
    int? Width,
    int? Height,
    PhotoStatus Status,
    string? StatusReason,
    string? ContributorName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UploadedAt,
    DateTimeOffset? ProcessedAt
);
