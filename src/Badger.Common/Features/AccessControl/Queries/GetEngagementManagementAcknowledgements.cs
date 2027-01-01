using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Queries;

[Discriminator("bdgrz.service-engagement.management-acknowledgements.get", 1)]
public sealed record GetEngagementManagementAcknowledgements(Uuid TenantId, Uuid EngagementId)
    : IReadOnlyRequest, IRequest<IReadOnlyList<EngagementManagementAcknowledgementView>>, IIndependenceAdministrationRequest, ICallable;
