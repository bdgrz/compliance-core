using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Remediation.Contracts;
namespace Badger.Features.Remediation.Commands;

/// <summary>A personal review of the current requested waiver; HTTP only.</summary>
[Discriminator("bdgrz.waiver.review", 1)]
public sealed record ReviewWaiver(Uuid CommandId, Uuid TenantId, Uuid WaiverId,
    long ExpectedRevision, bool Approve, string? Comments = null) : IRequest, IIdentifiedRequest,
    IWaiverManagementRequest, IClientManagementMutationRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
