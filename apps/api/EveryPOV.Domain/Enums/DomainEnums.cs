namespace EveryPOV.Domain.Enums;

public enum AccountStatus
{
    Active = 1,
    Suspended = 2,
    PendingDeletion = 3,
    Deleted = 4
}

public enum EventVisibility
{
    Private = 1,
    Unlisted = 2
}

public enum EventStatus
{
    Draft = 1,
    Active = 2,
    Closed = 3,
    Archived = 4,
    DeletionPending = 5,
    Deleted = 6
}

public enum StorageProviderType
{
    GoogleDrive = 1,
    S3Compatible = 2
}

public enum StorageConnectionStatus
{
    Connected = 1,
    Revoked = 2,
    Error = 3,
    Disconnected = 4
}

public enum ParticipantRole
{
    Organiser = 1,
    Guest = 2
}

public enum ParticipantStatus
{
    Active = 1,
    Removed = 2,
    Blocked = 3
}

public enum InvitationStatus
{
    Active = 1,
    Expired = 2,
    Revoked = 3,
    Exhausted = 4
}

public enum PhotoStatus
{
    Pending = 1,
    Uploading = 2,
    Uploaded = 3,
    Processing = 4,
    Ready = 5,
    Failed = 6,
    Rejected = 7,
    Quarantined = 8,
    Deleted = 9
}

public enum PhotoJobType
{
    ValidateAndThumbnail = 1,
    DeleteStorageObjects = 2
}

public enum JobStatus
{
    Queued = 1,
    Processing = 2,
    Succeeded = 3,
    Failed = 4,
    DeadLetter = 5
}

public enum ReportStatus
{
    Open = 1,
    UnderReview = 2,
    Resolved = 3,
    Dismissed = 4
}
