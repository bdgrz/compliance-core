using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceUse.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessReviews.Authorizers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AccessReviews.Models;

/// <summary>The acting member of an authorized access-review request.</summary>
readonly record struct AccessReviewActor(Uuid UserId, Uuid MemberId, ActorReference Reference)
{
    public static AccessReviewActor From<T>(IRequestContext<T> context) where T : IRequestBase
    {
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : throw new InvalidOperationException("AccessReviewAuthorizer must reject this actor.");
        var tenantId = ((IAccessReviewRequest)context.Request).TenantId;
        var memberId = RbacIds.Member(tenantId, userId);
        return new AccessReviewActor(userId, memberId,
            ActorReference.ForMember(memberId, UserIdentityClaims.BdgrzDisplay(context.Actor, userId)));
    }
}
