using Cntryl.Portia;
using Badger.Features.Retention.Commands;

namespace Badger.Features.Retention.Authorizers;

/// <summary>Only the internal disclosure reaction can record the artifact owner's decision.</summary>
public sealed class RecordArtifactDisclosureDecisionAuthorizer : IRequestAuthorizer<RecordArtifactDisclosureDecision>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<RecordArtifactDisclosureDecision> context,
        CancellationToken ct) => ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
            "Only a requested disclosure's reaction may record the artifact's decision.")));
}
