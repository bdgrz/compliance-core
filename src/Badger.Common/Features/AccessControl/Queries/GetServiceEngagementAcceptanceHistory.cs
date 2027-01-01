using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Queries;

[Discriminator("bdgrz.service-engagement.acceptance-history.get", 1)]
public sealed record GetServiceEngagementAcceptanceHistory(Uuid TenantId, Uuid EngagementId)
    : IReadOnlyRequest, IRequest<IReadOnlyList<ServiceEngagementAcceptanceView>>, IIndependenceAdministrationRequest, ICallable;
