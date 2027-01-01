using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditorRequests.Commands;

/// <summary>Records the intentional delivery of the exact submitted (and, when required, approved) response version.</summary>
[Discriminator("bdgrz.auditor-requests.deliver-audit-response", 2)]
public sealed record DeliverAuditResponse(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid RequestId,
    Uuid ResponseId, long Version, string Recipient, string DeliveryReference, long ExpectedRevision)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
