using Cntryl.Portia;
namespace Badger.Features.AdvisorCollaboration.Projections;

sealed record AdvisorFeedbackWorkItemProjectionState(Uuid TenantId, Uuid ProgramId, Uuid HandoffId, Uuid FeedbackId,
    Uuid LastEventId, ulong LastAggregateVersion);
