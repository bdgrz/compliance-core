using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Queries;

[Discriminator("bdgrz.service-engagement.acceptance.get", 1)]
public sealed record GetServiceEngagementAcceptance(Uuid TenantId, Uuid EngagementId)
    : IReadOnlyRequest, IRequest<ServiceEngagementAcceptanceView>, IIndependenceAdministrationRequest, ICallable;
