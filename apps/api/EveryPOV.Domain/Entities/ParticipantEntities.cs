using EveryPOV.Domain.Enums;

namespace EveryPOV.Domain.Entities;

public sealed class GuestSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EventId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public DateTimeOffset ConsentAcceptedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Event Event { get; set; } = null!;
    public Participant? Participant { get; set; }
}

public sealed class Participant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EventId { get; set; }
    public Guid? UserId { get; set; }
    public Guid? GuestSessionId { get; set; }
    public string? DisplayName { get; set; }
    public ParticipantRole Role { get; set; } = ParticipantRole.Guest;
    public ParticipantStatus Status { get; set; } = ParticipantStatus.Active;
    public DateTimeOffset JoinedAt { get; set; } = DateTimeOffset.UtcNow;

    public Event Event { get; set; } = null!;
    public GuestSession? GuestSession { get; set; }
    public ICollection<Photo> Photos { get; set; } = new List<Photo>();
}

public sealed class Invitation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EventId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset? ExpiresAt { get; set; }
    public int? MaxUses { get; set; }
    public int UsageCount { get; set; }
    public InvitationStatus Status { get; set; } = InvitationStatus.Active;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Event Event { get; set; } = null!;
}
