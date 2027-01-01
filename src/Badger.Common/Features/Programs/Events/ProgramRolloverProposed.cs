using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Models;
namespace Badger.Features.Programs.Events;

/// <summary>Records the ProgramRolloverProposed domain fact for one tenant-owned subject revision.</summary>
[Discriminator("bdgrz.programs.program-rollover-proposed", 2)]
public sealed record ProgramRolloverProposed(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    ProgramRolloverView State,
    DateTimeOffset OccurredAt) : DomainEvent;
