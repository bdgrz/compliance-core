using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Examinations.Commands;

/// <summary>Records the amend type iiperiod close intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.examinations.amend-type-iiperiod-close", 2)]
public sealed record AmendTypeIIPeriodClose(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid PeriodId, Uuid CloseSnapshotId, long ExpectedRevision, string AmendmentReason) : IRequest<UnitResult>, IIdentifiedRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
