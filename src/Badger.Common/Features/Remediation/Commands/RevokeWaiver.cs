using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Remediation.Contracts;
namespace Badger.Features.Remediation.Commands;

/// <summary>A personal revocation of an approved, unexpired waiver; HTTP only.</summary>
[Discriminator("bdgrz.waiver.revoke", 1)]
public sealed record RevokeWaiver(Uuid CommandId, Uuid TenantId, Uuid WaiverId,
    long ExpectedRevision, string Reason) : IRequest, IIdentifiedRequest,
    IWaiverManagementRequest, IClientManagementMutationRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
