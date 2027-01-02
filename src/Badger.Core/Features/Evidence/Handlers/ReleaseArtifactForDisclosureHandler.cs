using Cntryl.Portia;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Commands;
using Badger.Features.Evidence.Models;

namespace Badger.Features.Evidence.Handlers;

/// <summary>Lets the artifact owner decide one requested disclosure against its own current facts.</summary>
public sealed class ReleaseArtifactForDisclosureHandler(IAggregateExecutor executor, TimeProvider clock)
    : IRequestHandler<ReleaseArtifactForDisclosure, ArtifactDisclosureRelease>
{
    public ValueTask<Result<ArtifactDisclosureRelease>> HandleAsync(
        IRequestContext<ReleaseArtifactForDisclosure> context, CancellationToken ct)
    {
        if (!RequestActor.IsSystem(context.Actor))
            return ValueTask.FromResult(Result<ArtifactDisclosureRelease>.Failure(new RequestError(
                RequestErrorKind.Forbidden, "Only a requested disclosure's reaction may release an artifact.")));
        var request = context.Request;
        return executor.ExecuteAsync(new EvidenceArtifact(request.TenantId, request.ArtifactId), artifact =>
            AggregateOutcome.CommitOnSuccess(Result<ArtifactDisclosureRelease>.Success(
                artifact.ReleaseForDisclosure(request.DisclosureId, request.ArtifactRevision,
                    clock.GetUtcNow()))), context, ct);
    }
}
