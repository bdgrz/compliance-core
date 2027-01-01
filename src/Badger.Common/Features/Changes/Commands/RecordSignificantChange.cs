using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Changes.Models;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.Changes.Commands;

/// <summary>Records the record significant change intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.changes.record-significant-change", 3)]
public sealed record RecordSignificantChange(Uuid TenantId, Uuid ProgramId, Uuid ChangeId, SignificantChangeContent Content) : IRequest<UnitResult>, IIdentifiedRequest, IRestrictedComplianceRecordMutationRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => ChangeId;
}
