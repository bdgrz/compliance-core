using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Changes.Models;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.Changes.Commands;

/// <summary>Records the assess significant change intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.changes.assess-significant-change", 3)]
public sealed record AssessSignificantChange(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid ChangeId, long ExpectedRevision, SignificantChangeImpactContent Content) : IRequest<UnitResult>, IIdentifiedRequest, IRestrictedComplianceRecordMutationRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
