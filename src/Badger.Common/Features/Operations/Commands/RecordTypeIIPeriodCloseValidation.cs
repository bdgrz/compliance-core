using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Operations.Commands;

/// <summary>Records the server-reconciled exact source population at the completed observation interval.</summary>
[Discriminator("bdgrz.operations.record-type-ii-period-close-validation", 1)]
public sealed record RecordTypeIIPeriodCloseValidation(Uuid CommandId, Uuid TenantId, Uuid ProgramId,
    Uuid PeriodId, long ExpectedRevision) : IRequest<UnitResult>, IIdentifiedRequest, IProgramScopedRequest,
    IClientManagementMutationRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
