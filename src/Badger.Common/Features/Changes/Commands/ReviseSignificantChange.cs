using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Changes.Models;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.Changes.Commands;

/// <summary>Records the revise significant change intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.changes.revise-significant-change", 3)]
public sealed record ReviseSignificantChange(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid ChangeId, long ExpectedRevision, SignificantChangeContent Content, string ChangeReason) : IRequest<UnitResult>, IIdentifiedRequest, IRestrictedComplianceRecordMutationRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
