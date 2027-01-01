using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.AuditPackages.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditPackages.Commands;

/// <summary>Internal source-scoped effect; the target verifies the committed source and frozen intent.</summary>
[Discriminator("bdgrz.audit-packages.materialize-recorded-audit-package-delivery", 1)]
public sealed record MaterializeRecordedAuditPackageDelivery(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid PackageId, Uuid DeliveryId, long ManifestVersion)
    : IRequest<ReceiverOutcome>, IAuditPackageReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
