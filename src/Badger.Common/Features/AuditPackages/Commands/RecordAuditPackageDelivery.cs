using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditPackages.Commands;

/// <summary>Authored package intent whose exact first-owner acceptance is replayed on every identical retry.</summary>
[Discriminator("bdgrz.audit-packages.record-audit-package-delivery", 2)]
public sealed record RecordAuditPackageDelivery(Uuid TenantId, Uuid ProgramId, Uuid PackageId, long PackageVersion, string Recipient, DateTimeOffset DeliveredAt, string DeliveryReference, Uuid DeliveryId, long ExpectedManifestRevision)
    : IRequest<OperationAcceptedResponse>, IProgramScopedRequest, IClientManagementMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => DeliveryId;
}
