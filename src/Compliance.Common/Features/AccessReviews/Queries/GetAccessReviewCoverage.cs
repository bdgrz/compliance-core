using Cntryl.Portia;
using Bdgrz.Compliance.Features.AccessReviews.Contracts;
using Bdgrz.Compliance.Features.AccessReviews.Models;
namespace Bdgrz.Compliance.Features.AccessReviews.Queries;

/// <summary>Reconciles each in-scope system instance to an accepted population or an approved exception.</summary>
[Discriminator("bdgrz.access_review.coverage.get", 1)]
public sealed record GetAccessReviewCoverage(Uuid TenantId, Uuid ApplicationId, DateTimeOffset? AsOf = null)
    : IReadOnlyRequest, IRequest<AccessReviewCoverageView>, IAccessReviewRequest, ICallable;
