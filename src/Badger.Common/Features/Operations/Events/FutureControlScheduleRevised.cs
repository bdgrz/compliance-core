using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Operations.Events;

/// <summary>Records the FutureControlScheduleRevised domain fact for one tenant-owned subject revision.</summary>
[Discriminator("bdgrz.operations.future-control-schedule-revised", 1)]
public sealed record FutureControlScheduleRevised(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    DateTimeOffset OccurredAt) : DomainEvent;
