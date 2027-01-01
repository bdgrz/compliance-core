using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Evidence.Models;
namespace Badger.Features.AuditPopulations.Events;

/// <summary>Records the AuditPopulationGenerated domain fact for one tenant-owned subject revision.</summary>
[Discriminator("bdgrz.auditpopulations.audit-population-generated", 2)]
public sealed record AuditPopulationGenerated(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    AuditPopulationView State,
    DateTimeOffset OccurredAt) : DomainEvent;
