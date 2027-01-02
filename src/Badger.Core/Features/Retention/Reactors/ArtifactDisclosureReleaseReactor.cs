using Cntryl.Portia;
using Badger.Features.Evidence.Commands;
using Badger.Features.Retention.Aggregates;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Events;

namespace Badger.Features.Retention.Reactors;

/// <summary>
///     Asks the artifact owner to release its content to a requested disclosure, then records the answer on the
///     disclosure. Both owners accept an exact repeat, so a restart between the two steps resumes safely.
/// </summary>
public sealed partial class ArtifactDisclosureReleaseReactor(IRequestBus bus)
    : IReactor,
        IReactorHandler<ArtifactDisclosureRequested>
{
    public const string WorkloadName = "ArtifactDisclosureReleaseV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<ArtifactDisclosureRequested> context,
        CancellationToken ct)
    {
        var requested = context.Trigger;
        if (requested.Metadata.IsAudit || !ReferenceEquals(requested, context.Source.Event) ||
            context.Source.Stream != new ArtifactDisclosure(requested.TenantId, requested.SubjectId).Stream)
            throw new InvalidOperationException("A disclosure release requires the exact committed disclosure request.");
        var decision = await bus.SendAsync(new ReleaseArtifactForDisclosure(requested.TenantId,
            requested.State.ArtifactId, requested.SubjectId, requested.ArtifactRevision), context, ct)
            .ConfigureAwait(false);
        return decision.IsSuccess
            ? await bus.SendAsync(new RecordArtifactDisclosureDecision(requested.TenantId, requested.SubjectId,
                decision.Value.Released, decision.Value.RefusalReason), context, ct).ConfigureAwait(false)
            : Result.Failure(decision.Error);
    }
}
