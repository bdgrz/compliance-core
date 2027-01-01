using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AccessReviews.Authorizers;

/// <summary>Only the trusted process worker may dispatch the access review launch and completion receivers.</summary>
sealed class AccessReviewReceiverAuthorizer : IRequestAuthorizer<IAccessReviewReceiver>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<IAccessReviewReceiver> context, CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only the internal access review processes may dispatch access review receivers.")));
}
