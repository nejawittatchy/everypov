using EveryPOV.Domain.Enums;

namespace EveryPOV.Domain.Rules;

public static class StateTransitions
{
    public static bool CanTransitionEvent(EventStatus from, EventStatus to) => (from, to) switch
    {
        (EventStatus.Draft, EventStatus.Active) => true,
        (EventStatus.Draft, EventStatus.DeletionPending) => true,
        (EventStatus.Active, EventStatus.Closed) => true,
        (EventStatus.Active, EventStatus.DeletionPending) => true,
        (EventStatus.Closed, EventStatus.Active) => true,
        (EventStatus.Closed, EventStatus.Archived) => true,
        (EventStatus.Closed, EventStatus.DeletionPending) => true,
        (EventStatus.Archived, EventStatus.DeletionPending) => true,
        (EventStatus.DeletionPending, EventStatus.Deleted) => true,
        _ => false
    };

    public static bool CanTransitionPhoto(PhotoStatus from, PhotoStatus to) => (from, to) switch
    {
        (PhotoStatus.Pending, PhotoStatus.Uploading) => true,
        (PhotoStatus.Pending, PhotoStatus.Uploaded) => true,
        (PhotoStatus.Uploading, PhotoStatus.Uploaded) => true,
        (PhotoStatus.Uploading, PhotoStatus.Failed) => true,
        (PhotoStatus.Uploaded, PhotoStatus.Processing) => true,
        (PhotoStatus.Uploaded, PhotoStatus.Rejected) => true,
        (PhotoStatus.Processing, PhotoStatus.Ready) => true,
        (PhotoStatus.Processing, PhotoStatus.Failed) => true,
        (PhotoStatus.Processing, PhotoStatus.Quarantined) => true,
        (PhotoStatus.Failed, PhotoStatus.Processing) => true,
        (PhotoStatus.Ready, PhotoStatus.Rejected) => true,
        (PhotoStatus.Pending, PhotoStatus.Deleted) => true,
        (PhotoStatus.Uploaded, PhotoStatus.Deleted) => true,
        (PhotoStatus.Ready, PhotoStatus.Deleted) => true,
        (PhotoStatus.Failed, PhotoStatus.Deleted) => true,
        (PhotoStatus.Rejected, PhotoStatus.Deleted) => true,
        (PhotoStatus.Quarantined, PhotoStatus.Deleted) => true,
        _ => false
    };
}
