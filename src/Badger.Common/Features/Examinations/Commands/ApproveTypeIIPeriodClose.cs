using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Examinations.Commands;

/// <summary>Records the approve type iiperiod close intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.examinations.approve-type-iiperiod-close", 3)]
public sealed record ApproveTypeIIPeriodClose(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid PeriodId,
    long ExpectedRevision, string Rationale, IReadOnlyList<Uuid> AcknowledgedMaterialItemIds)
    : IRequest<UnitResult>, IIdentifiedRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
