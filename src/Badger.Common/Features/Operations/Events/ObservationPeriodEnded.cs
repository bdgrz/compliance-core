using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Operations.Events;

/// <summary>Records the ObservationPeriodEnded domain fact for one tenant-owned subject revision.</summary>
[Discriminator("bdgrz.operations.observation-period-ended", 1)]
public sealed record ObservationPeriodEnded(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    DateTimeOffset OccurredAt) : DomainEvent;
