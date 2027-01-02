using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Services;
using Badger.Features.Operations.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Evidence.Events;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Evidence.Reactors;
/// <summary>
///     Applies the storage effect of each committed inspection verdict and quarantine release, from tenant artifact
///     history, without rescanning or changing events.
/// </summary>
public sealed partial class EvidenceArtifactInspectionEffectsReactor(EvidenceArtifactStorageReconciler reconciler)
    : IReactor,
      IReactorHandler<EvidenceArtifactInspected>,
      IReactorHandler<EvidenceArtifactQuarantineReleased>
{
    public const string WorkloadName = "EvidenceArtifactInspectionEffectsV1";

    public ValueTask<Result> HandleAsync(IReactorContext<EvidenceArtifactInspected> context, CancellationToken ct) =>
        ReconcileAsync(context.Source.Stream, context.Trigger.TenantId, context.Trigger.ArtifactId, ct);

    public ValueTask<Result> HandleAsync(IReactorContext<EvidenceArtifactQuarantineReleased> context,
        CancellationToken ct) =>
        ReconcileAsync(context.Source.Stream, context.Trigger.TenantId, context.Trigger.ArtifactId, ct);

    async ValueTask<Result> ReconcileAsync(EventStreamAddress stream, Uuid tenantId, Uuid artifactId,
        CancellationToken ct)
    {
        if (tenantId == Uuid.Empty || artifactId == Uuid.Empty ||
            stream != EvidenceStreams.Address(tenantId, artifactId))
            throw new InvalidOperationException("The evidence inspection source identity does not match its trigger.");
        var result = await reconciler.ReconcileAsync(tenantId, artifactId, ct).ConfigureAwait(false);
        if (!result.IsSuccess)
            throw new InvalidOperationException(result.Error!.Message);
        return Result.Success;
    }
}
