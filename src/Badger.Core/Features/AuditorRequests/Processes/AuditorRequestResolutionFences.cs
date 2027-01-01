using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Processes;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Commands;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Handlers;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AuditorRequests.Processes;

/// <summary>
///     Ends a pending resolution that can definitely never resolve the request: the resolution is canceled first, which
///     fences the delayed completion against late delivery, and only then is every response use settled as canceled,
///     including the uses that were never acquired, so a delayed acquisition is refused. All effects use the deterministic
///     command ids the process driver would use, so a later driver step replays them. A resolution that already resolved
///     the request recovers forward. Nothing is inferred from missing native state.
/// </summary>
sealed class AuditorRequestResolutionFences(IRequestBus bus, IImmutableContentStore content)
{
    public async ValueTask<Result<ReceiverOutcome>> AbortAsync(AuditorRequestResolution resolution,
        NativeFactReference source, ImmutableContentRef intentReference, string reason, Uuid? responseId,
        IExecutionContext context, CancellationToken ct)
    {
        var (request, intent, decision) = (resolution.Request!, resolution.Intent!, resolution.Decision!);
        var episode = intent.Header.Episode;
        var accepted = resolution.History!.AcceptedResolution(intent.Header.RootOperationId)
            ?? throw new ImmutableContentUnavailableException("The exact resolution admission is not visible yet.");
        var proof = request.TerminalResolution(intent.Header.RootOperationId) is AuditorRequestResolutionCanceled prior
            ? prior.SourceProofs ?? throw new ImmutableContentIntegrityException("The original cancellation has no failure proof.")
            : await AuditorContent.WriteAsync(content, resolution.TenantId, AuditorContent.FailureSchema,
                new AuditorRequestFailureProof(decision.ProgramId, request.RequestId, reason, responseId,
                    intent.Header.RootOperationId, (long)intent.ParentGeneration,
                    NativeFactReference.Of(request.Stream, accepted), intentReference), ct).ConfigureAwait(false);
        var abortId = AuditorRequestResolutionEffects.ReceiverCommandId(source.EventId,
            nameof(AbortAuditorRequestResolution), null, episode);
        var aborted = await bus.SendAsync(new AbortAuditorRequestResolution(abortId, intent.Header.RootOperationId,
            request.Stream, (long)intent.ParentGeneration, 0, proof), context, ct).ConfigureAwait(false);
        if (!aborted.IsSuccess)
            return aborted;
        // A resolution that already resolved the request recovers forward: its own settlement releases the uses.
        if (aborted.Value is not (ReceiverOutcome.Applied or ReceiverOutcome.Replayed))
            return aborted;
        var canceled = aborted.Value switch
        {
            ReceiverOutcome.Applied applied => applied.Fact,
            ReceiverOutcome.Replayed replayed => replayed.Fact,
            _ => throw new InvalidOperationException("An abort that was not applied is handled above."),
        };
        var settled = await SettleCanceledAsync(resolution, canceled, source, intentReference, context, ct)
            .ConfigureAwait(false);
        return settled.IsSuccess ? SourceUseReceiverSupport.Superseded(reason, canceled) : settled;
    }

    /// <summary>Settles every response use of a canceled resolution as canceled, in canonical key order.</summary>
    public async ValueTask<Result<ReceiverOutcome>> SettleCanceledAsync(AuditorRequestResolution resolution,
        NativeFactReference canceled, NativeFactReference source, ImmutableContentRef intentReference,
        IExecutionContext context, CancellationToken ct)
    {
        var (request, intent, decision) = (resolution.Request!, resolution.Intent!, resolution.Decision!);
        var tenant = resolution.TenantId;
        IReadOnlyList<AdmittedRequestChild> children;
        try
        {
            children = await AuditorRequestResolutionProofs.ChildrenAsync(content, tenant, intent, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            return SourceUseReceiverSupport.Transient($"The admitted child manifest cannot be verified: {exception.Message}");
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return SourceUseReceiverSupport.Permanent($"The admitted child manifest cannot be verified: {exception.Message}");
        }

        foreach (var child in children.Where(static child => child.Kind == AdmittedRequestChildKind.Response)
                     .OrderBy(item => AuditorRequestResolutionEffects.ResponseKey(tenant, decision.ProgramId,
                         request.RequestId, item.ChildId), Badger.Features.Kernel.Services.StreamKeyOrder.Instance))
        {
            var response = new AuditorResponse(tenant, decision.ProgramId, request.RequestId, child.ChildId);
            var key = AuditorRequestResolutionEffects.ResponseKey(tenant, decision.ProgramId, request.RequestId,
                child.ChildId);
            var settlementId = AuditorRequestResolutionEffects.ReceiverCommandId(source.EventId,
                nameof(SettleAuditorResponseRequestResolutionUse), key, intent.Header.Episode);
            var settled = await bus.SendAsync(new SettleAuditorResponseRequestResolutionUse(settlementId, canceled,
                response.Stream, intent.Header.RootOperationId, (long)intent.ParentGeneration, null, intentReference,
                child.ChildId, request.RequestId, decision.ProgramId, SourceUseSettlementDisposition.Canceled), context, ct)
                .ConfigureAwait(false);
            if (!settled.IsSuccess)
                return settled;
        }

        return SourceUseReceiverSupport.Applied(canceled);
    }
}
