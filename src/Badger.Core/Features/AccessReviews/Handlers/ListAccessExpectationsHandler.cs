using Cntryl.Portia;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Queries;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.Applications.Readers;
namespace Badger.Features.AccessReviews.Handlers;

public sealed class ListAccessExpectationsHandler(AccessExpectationsReader expectations,
    IApplicationDirectoryReader applications, RestrictedApplicationVisibility visibility)
    : IRequestHandler<ListAccessExpectations, AccessExpectationsView>
{
    public async ValueTask<Result<AccessExpectationsView>> HandleAsync(
        IRequestContext<ListAccessExpectations> context, CancellationToken ct)
    {
        var request = context.Request;
        var instance = await applications.GetInstanceAsync(request.TenantId,
            request.SystemInstanceId, ct).ConfigureAwait(false);
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : Uuid.Empty;
        if (instance is null || !await visibility.CanReadSystemInstanceAsync(request.TenantId,
                userId, instance.ApplicationId, request.SystemInstanceId, ct)
            .ConfigureAwait(false))
            return AccessReviewOutcome.Failure<AccessExpectationsView>(RequestErrorKind.NotFound,
                "The system instance was not found.");
        var ledger = await expectations.ReadAsync(request.TenantId, request.SystemInstanceId, ct)
            .ConfigureAwait(false);
        return Result<AccessExpectationsView>.Success(ledger.ToView());
    }
}
