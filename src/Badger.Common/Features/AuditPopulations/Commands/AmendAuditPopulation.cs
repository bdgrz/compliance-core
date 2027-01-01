using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditPopulations.Commands;

/// <summary>Amends a frozen population with a new source snapshot and complete changed-row content.</summary>
[Discriminator("bdgrz.audit-populations.amend-audit-population", 3)]
public sealed record AmendAuditPopulation(Uuid CommandId,
    Uuid TenantId,
    Uuid ProgramId,
    Uuid PopulationId,
    long ExpectedRevision,
    string AmendmentReason,
    AuditPopulationSourceSnapshotContent SourceSnapshot,
    IReadOnlyList<AuditPopulationRowContent> ChangedRows) : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
