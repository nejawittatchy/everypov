using EveryPOV.Domain.Enums;

namespace EveryPOV.Application.Contracts;

// Guest Sessions & Participants
public sealed record JoinEventRequest(
    string? DisplayName,
    string? Password,
    string? InvitationToken,
    bool ConsentAccepted
);

public sealed record GuestSessionDto(
    Guid EventId,
    string AccessCode,
    Guid ParticipantId,
    string? DisplayName,
    ParticipantRole Role,
    DateTimeOffset ExpiresAt,
    EventPermissionsDto Permissions,
    bool AcceptsContributionsNow
);

public sealed record ParticipantSummaryDto(
    Guid Id,
    string? DisplayName,
    ParticipantRole Role,
    ParticipantStatus Status,
    int PhotoCount,
    DateTimeOffset JoinedAt
);

// Invitations
public sealed record CreateInvitationRequest(
    DateTimeOffset? ExpiresAt,
    int? MaxUses
);

public sealed record CreatedInvitationDto(
    Guid Id,
    string InviteUrl,
    string Token,
    DateTimeOffset? ExpiresAt,
    int? MaxUses,
    InvitationStatus Status,
    DateTimeOffset CreatedAt
);

public sealed record InvitationSummaryDto(
    Guid Id,
    DateTimeOffset? ExpiresAt,
    int? MaxUses,
    int UsageCount,
    InvitationStatus Status,
    DateTimeOffset CreatedAt
);

public sealed record ValidateInvitationResultDto(
    bool Valid,
    string? Reason,
    string? EventAccessCode,
    string? EventName
);
