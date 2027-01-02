using Cntryl.Portia;
using Badger.Features.Risks.Contracts;
namespace Badger.Features.Risks.Authorizers;

/// <summary>Only the trusted process worker may dispatch the receivers of a pending risk decision.</summary>
sealed class RiskDecisionReceiverAuthorizer : IRequestAuthorizer<IRiskDecisionReceiver>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<IRiskDecisionReceiver> context, CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only the internal risk decision process may dispatch its receivers.")));
}
