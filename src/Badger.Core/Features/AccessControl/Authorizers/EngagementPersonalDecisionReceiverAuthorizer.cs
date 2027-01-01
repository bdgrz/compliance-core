using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Authorizers;

/// <summary>Only the trusted process worker may dispatch engagement personal decision receivers.</summary>
sealed class EngagementPersonalDecisionReceiverAuthorizer : IRequestAuthorizer<IEngagementPersonalDecisionReceiver>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<IEngagementPersonalDecisionReceiver> context,
        CancellationToken ct) => ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
            "Only the internal personal decision process may dispatch its receivers.")));
}
