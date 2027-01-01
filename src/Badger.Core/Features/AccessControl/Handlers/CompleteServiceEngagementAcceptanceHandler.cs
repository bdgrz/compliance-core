using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     Records the accepted engagement after the irreversible authorization. The snapshot is derived from the frozen
///     evidence at the server-frozen decision instant, never from anything read since, and the engagement revision
///     advances exactly once. The completion can never precede the authorization and always finishes forward.
/// </summary>
sealed class CompleteServiceEngagementAcceptanceHandler(EngagementCompletion completion)
    : IRequestHandler<CompleteServiceEngagementAcceptance, ReceiverOutcome>
{
    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(
        IRequestContext<CompleteServiceEngagementAcceptance> context, CancellationToken ct)
    {
        var command = context.Request;
        var loaded = await completion.PrepareAsync(command.Source, command.Intent, command.OperationId,
            command.CommandId, command.Target, command.Generation, command.EngagementId, command.ServiceEpoch,
            command.CommitmentProofManifest, EngagementIndependenceOperationKind.Acceptance, ct)
            .ConfigureAwait(false);
        if (loaded.Error is not null)
            return Result<ReceiverOutcome>.Failure(loaded.Error);
        var (owner, operation, intent) = (loaded.Owner!, loaded.Operation!, loaded.Intent!);
        var evidence = await completion.ReadEvidenceAsync(intent, ct).ConfigureAwait(false);
        var view = EngagementAcceptanceViews.Accepted(evidence, intent.Header.OriginalActor,
            operation.Authorized!.DecisionAt);
        var viewReference = await completion.WriteAsync(owner.TenantId, owner.Stream, command.OperationId,
            EngagementAcceptanceEffects.AcceptanceSchema, view, ct).ConfigureAwait(false);
        var result = await completion.WriteResultAsync(owner.TenantId, owner.Stream, command.OperationId, viewReference, ct)
            .ConfigureAwait(false);
        return await completion.AppendAsync(loaded, command.CommandId, nameof(CompleteServiceEngagementAcceptance),
            command.Source, context, (fresh, provenance) => fresh.RecordAcceptance(provenance, viewReference, result),
            ct).ConfigureAwait(false);
    }
}
