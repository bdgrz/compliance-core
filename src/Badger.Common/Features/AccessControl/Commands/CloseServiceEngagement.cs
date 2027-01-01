using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Commands;

/// <summary>Closes one open service engagement at its current revision.</summary>
[Discriminator("bdgrz.service-engagement.close", 1)]
public sealed record CloseServiceEngagement(Uuid CommandId, Uuid TenantId, Uuid EngagementId, long ExpectedRevision,
    string Reason)
    : IRequest<ServiceEngagementView>, IIndependenceAdministrationRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
