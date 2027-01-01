using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Operations.Events;

/// <summary>Records the GovernanceReviewScheduled domain fact for one tenant-owned subject revision.</summary>
[Discriminator("bdgrz.operations.governance-review-scheduled", 1)]
public sealed record GovernanceReviewScheduled(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    DateTimeOffset OccurredAt) : DomainEvent;
