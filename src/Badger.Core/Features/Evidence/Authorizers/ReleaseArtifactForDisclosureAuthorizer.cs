using Cntryl.Portia;
using Badger.Features.Evidence.Commands;

namespace Badger.Features.Evidence.Authorizers;

/// <summary>Only the internal disclosure reaction can ask an artifact for its release.</summary>
public sealed class ReleaseArtifactForDisclosureAuthorizer : IRequestAuthorizer<ReleaseArtifactForDisclosure>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<ReleaseArtifactForDisclosure> context, CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor) ? Result.Success : Result.Failure(new RequestError(
            RequestErrorKind.Forbidden, "Only a requested disclosure's reaction may release an artifact.")));
}
