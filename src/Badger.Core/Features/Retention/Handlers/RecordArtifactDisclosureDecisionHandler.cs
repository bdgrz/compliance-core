using Cntryl.Portia;
using Badger.Features.Retention.Aggregates;
using Badger.Features.Retention.Commands;

namespace Badger.Features.Retention.Handlers;

/// <summary>Records the artifact owner's release or refusal on the disclosure that asked for it.</summary>
public sealed class RecordArtifactDisclosureDecisionHandler(IAggregateExecutor executor, TimeProvider clock)
    : IRequestHandler<RecordArtifactDisclosureDecision>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RecordArtifactDisclosureDecision> context,
        CancellationToken ct)
    {
        if (!RequestActor.IsSystem(context.Actor))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only a requested disclosure's reaction may record the artifact's decision.")));
        var request = context.Request;
        return executor.ExecuteAsync(new ArtifactDisclosure(request.TenantId, request.DisclosureId),
            disclosure => AggregateOutcome.CommitOnSuccess(request.Released
                ? disclosure.ConfirmRelease(clock.GetUtcNow())
                : disclosure.RecordRefusal(request.RefusalReason, clock.GetUtcNow())), context, ct);
    }
}
