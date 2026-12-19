using EveryPOV.Domain.Enums;

namespace EveryPOV.Domain.Entities;

public sealed class GoogleDriveConnection
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string GoogleAccountEmail { get; set; } = string.Empty;
    public string? GoogleSubjectId { get; set; }
    public string EncryptedRefreshToken { get; set; } = string.Empty;
    public string? RootFolderId { get; set; }
    public string Scopes { get; set; } = string.Empty;
    public StorageConnectionStatus Status { get; set; } = StorageConnectionStatus.Connected;
    public string? LastError { get; set; }
    public DateTimeOffset ConnectedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<Event> Events { get; set; } = new List<Event>();
}

public sealed class Event
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public Guid? StorageConnectionId { get; set; }
    public StorageProviderType StorageProvider { get; set; } = StorageProviderType.GoogleDrive;
    public string? DriveFolderId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTimeOffset EventDate { get; set; }
    public string TimeZoneId { get; set; } = "UTC";
    public string? Location { get; set; }
    public Guid? CoverPhotoId { get; set; }
    public string AccessCode { get; set; } = string.Empty;
    public string? PasswordHash { get; set; }
    public EventVisibility Visibility { get; set; } = EventVisibility.Unlisted;
    public EventStatus Status { get; set; } = EventStatus.Draft;
    public DateTimeOffset UploadEndsAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public GoogleDriveConnection? StorageConnection { get; set; }
    public EventPermissions? Permissions { get; set; }
    public ICollection<Participant> Participants { get; set; } = new List<Participant>();
    public ICollection<GuestSession> GuestSessions { get; set; } = new List<GuestSession>();
    public ICollection<Invitation> Invitations { get; set; } = new List<Invitation>();
    public ICollection<Photo> Photos { get; set; } = new List<Photo>();
    public ICollection<Report> Reports { get; set; } = new List<Report>();
}

public sealed class EventPermissions
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EventId { get; set; }
    public bool AllowUploads { get; set; } = true;
    public bool AllowGalleryViewing { get; set; } = true;
    public bool AllowDownloads { get; set; } = false;
    public bool AllowAnonymousDisplay { get; set; } = true;
    public bool RequireApproval { get; set; } = false;
    public bool AllowMultipleUploads { get; set; } = true;
    public bool RequireDisplayName { get; set; } = false;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Event Event { get; set; } = null!;
}
