using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Queries;

/// <summary>
/// Lists the access-review scope status of every system instance of one application from the
/// Fitz scope projection, for readiness visibility.
/// </summary>
[Discriminator("bdgrz.application.access_review_scopes.list", 1)]
public sealed record ListAccessReviewScopes(Uuid TenantId, Uuid ApplicationId,
    DateTimeOffset? AsOf = null, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<AccessReviewScopeStatusView>>, IRestrictedApplicationResourceReadRequest,
        ICallable;
