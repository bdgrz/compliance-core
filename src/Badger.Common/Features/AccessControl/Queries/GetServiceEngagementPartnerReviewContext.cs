using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Queries;

[Discriminator("bdgrz.service-engagement.partner-review-context.get", 1)]
public sealed record GetServiceEngagementPartnerReviewContext(Uuid TenantId, Uuid EngagementId)
    : IRequest<ServiceEngagementPartnerReviewContextView>, IPersonalEngagementPartnerRequest, ICallable;
