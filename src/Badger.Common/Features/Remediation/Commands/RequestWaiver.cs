using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Remediation.Contracts;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Commands;

[Discriminator("bdgrz.waiver.request", 1)]
public sealed record RequestWaiver(Uuid WaiverId, Uuid TenantId, string Rule,
    IReadOnlyList<WaiverScopeRecord> Scope, string Rationale, string CompensatingAction,
    DateTimeOffset ExpiresAt) : IRequest<PortiaCreateOutcome<WaiverRegistration>>, IIdentifiedRequest,
    IWaiverManagementRequest, IClientManagementMutationRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => WaiverId;
}
