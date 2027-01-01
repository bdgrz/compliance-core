using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Queries;

[Discriminator("bdgrz.system_instance.access_review_scope.get", 1)]
public sealed record GetAccessReviewScope(Uuid TenantId, Uuid ApplicationId,
    Uuid SystemInstanceId, DateTimeOffset? AsOf = null)
    : IReadOnlyRequest, IRequest<AccessReviewScopeView>, IRestrictedApplicationResourceReadRequest, ICallable;
