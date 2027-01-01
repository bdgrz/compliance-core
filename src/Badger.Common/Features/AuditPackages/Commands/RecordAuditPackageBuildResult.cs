using Cntryl.Portia;
using Badger.Features.AuditPackages.Contracts;
using Badger.Features.AuditPackages.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditPackages.Commands;

/// <summary>Successful-only callback rooted in the original committed build admission, never an attempt.</summary>
[Discriminator("bdgrz.audit-packages.record-audit-package-build-result", 2)]
public sealed record RecordAuditPackageBuildResult(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid PackageId, Uuid BuildId, AuditPackageBuildOutput Output)
    : IRequest<ReceiverOutcome>, IAuditPackageReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
