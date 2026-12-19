using EveryPOV.Domain.Enums;

namespace EveryPOV.Domain.Entities;

public sealed class Photo
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EventId { get; set; }
    public Guid ParticipantId { get; set; }
    public string? IdempotencyKey { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public StorageProviderType StorageProvider { get; set; } = StorageProviderType.GoogleDrive;
    public string? DriveFileId { get; set; }
    public string? StorageKey { get; set; }
    public string? ThumbnailKey { get; set; }
    public string ContentType { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public PhotoStatus Status { get; set; } = PhotoStatus.Pending;
    public string? StatusReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UploadedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }

    public Event Event { get; set; } = null!;
    public Participant Participant { get; set; } = null!;
    public ICollection<PhotoProcessingJob> ProcessingJobs { get; set; } = new List<PhotoProcessingJob>();
    public ICollection<Report> Reports { get; set; } = new List<Report>();
}

public sealed class PhotoProcessingJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PhotoId { get; set; }
    public PhotoJobType JobType { get; set; } = PhotoJobType.ValidateAndThumbnail;
    public JobStatus Status { get; set; } = JobStatus.Queued;
    public int Attempts { get; set; }
    public int MaxAttempts { get; set; } = 3;
    public string? LastError { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Photo Photo { get; set; } = null!;
}

public sealed class Report
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EventId { get; set; }
    public Guid? PhotoId { get; set; }
    public Guid? ReporterParticipantId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ReportStatus Status { get; set; } = ReportStatus.Open;
    public string? ResolutionNote { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ResolvedAt { get; set; }

    public Event Event { get; set; } = null!;
    public Photo? Photo { get; set; }
}

public sealed class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ActorUserId { get; set; }
    public Guid? EventId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public string? TargetId { get; set; }
    public string? SafeMetadataJson { get; set; }
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class EventAccessLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EventId { get; set; }
    public Guid? ParticipantId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? MetadataJson { get; set; }
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public Guid? ParticipantId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string PayloadReference { get; set; } = string.Empty;
    public DateTimeOffset? ReadAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
