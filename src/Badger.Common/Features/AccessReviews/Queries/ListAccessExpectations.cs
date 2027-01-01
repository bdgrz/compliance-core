using Cntryl.Portia;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AccessReviews.Models;
namespace Badger.Features.AccessReviews.Queries;

/// <summary>Reads a system instance's expectations and exceptions with their full history.</summary>
[Discriminator("bdgrz.access_expectation.list", 1)]
public sealed record ListAccessExpectations(Uuid TenantId, Uuid SystemInstanceId)
    : IReadOnlyRequest, IRequest<AccessExpectationsView>, IAccessReviewRequest, ICallable;
