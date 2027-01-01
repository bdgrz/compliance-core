using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditPopulations.Commands;

/// <summary>Records the freeze audit population intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.audit-populations.freeze-audit-population", 2)]
public sealed record FreezeAuditPopulation(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid PopulationId, long ExpectedRevision, string FreezeRationale) : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
