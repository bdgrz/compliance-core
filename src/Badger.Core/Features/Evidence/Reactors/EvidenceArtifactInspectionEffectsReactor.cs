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
/// <summary>Recovers verdict storage effects from tenant artifact history without rescanning or changing events.</summary>
public sealed partial class EvidenceArtifactInspectionEffectsReactor(EvidenceArtifactStorageReconciler reconciler)
    : IReactor,
      IReactorHandler<EvidenceArtifactInspected>
{
    public const string WorkloadName = "EvidenceArtifactInspectionEffectsV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<EvidenceArtifactInspected> context, CancellationToken ct)
    {
        var trigger = context.Trigger;
        if (context.Source.Stream.Realm != trigger.TenantId.ToString() ||
            trigger.TenantId == Uuid.Empty || trigger.ArtifactId == Uuid.Empty ||
            context.Source.Stream != EvidenceStreams.Address(trigger.TenantId, trigger.ArtifactId))
            throw new InvalidOperationException("The evidence inspection source identity does not match its trigger.");
        var result = await reconciler.ReconcileAsync(trigger.TenantId, trigger.ArtifactId, ct)
            .ConfigureAwait(false);
        if (!result.IsSuccess)
            throw new InvalidOperationException(result.Error!.Message);
        return Result.Success;
    }
}
