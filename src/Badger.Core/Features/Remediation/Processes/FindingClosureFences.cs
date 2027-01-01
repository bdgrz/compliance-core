using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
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
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Services;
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
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Handlers;
using Badger.Features.Providers.Projections;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Remediation.Processes;

/// <summary>
///     Ends a pending closure that can definitely never close the finding: the closure is canceled first, which fences
///     the delayed completion against late delivery, and only then is every action use settled as canceled, including the
///     uses that were never acquired, so a delayed acquisition is refused. All effects use the deterministic command ids
///     the process driver would use, so a later driver step replays them. A closure that already closed the finding
///     recovers forward. Nothing is inferred from missing native state.
/// </summary>
sealed class FindingClosureFences(IRequestBus bus, IImmutableContentStore content)
{
    public async ValueTask<Result<ReceiverOutcome>> AbortAsync(FindingClosure closure, NativeFactReference source,
        ImmutableContentRef intentReference, string reason, Uuid? actionId, IExecutionContext context, CancellationToken ct)
    {
        var (finding, intent, decision) = (closure.Finding!, closure.Intent!, closure.Decision!);
        if (finding.TerminalClosure(intent.Header.RootOperationId) is FindingClosureWithdrawn withdrawn)
        {
            var terminal = NativeFactReference.Of(finding.Stream, withdrawn);
            var settledWithdrawal = await SettleCanceledAsync(closure, terminal, source, intentReference, context, ct).ConfigureAwait(false);
            return settledWithdrawal.IsSuccess ? SourceUseReceiverSupport.Superseded("The closure proposal was withdrawn.", terminal) : settledWithdrawal;
        }
        var episode = intent.Header.Episode;
        var proof = finding.TerminalClosure(intent.Header.RootOperationId) is FindingClosureCanceled canceledClosure
            ? canceledClosure.SourceProofs ?? throw new ImmutableContentIntegrityException("The cancellation has no exact failure proof.")
            : await FindingContent.WriteAsync(content, closure.TenantId, FindingContent.FailureSchema, new FindingClosureFailureProof(decision.ProgramId, finding.FindingId, reason,
                actionId, source, intentReference, intent.Header.RootOperationId, (long)intent.ParentGeneration), ct).ConfigureAwait(false);
        var abortId = FindingClosureEffects.ReceiverCommandId(source.EventId, nameof(AbortFindingClosure), null, episode);
        var aborted = await bus.SendAsync(new AbortFindingClosure(abortId, intent.Header.RootOperationId, finding.Stream,
            (long)intent.ParentGeneration, 0, proof), context, ct).ConfigureAwait(false);
        if (!aborted.IsSuccess)
            return aborted;
        // A closure that already closed the finding recovers forward: its own settlement releases the uses.
        if (aborted.Value is not (ReceiverOutcome.Applied or ReceiverOutcome.Replayed))
            return aborted;
        var canceled = aborted.Value switch
        {
            ReceiverOutcome.Applied applied => applied.Fact,
            ReceiverOutcome.Replayed replayed => replayed.Fact,
            _ => throw new InvalidOperationException("An abort that was not applied is handled above."),
        };
        var settled = await SettleCanceledAsync(closure, canceled, source, intentReference, context, ct).ConfigureAwait(false);
        return settled.IsSuccess ? SourceUseReceiverSupport.Superseded(reason, canceled) : settled;
    }

    /// <summary>Settles every action use of a canceled closure as canceled, in canonical key order.</summary>
    public async ValueTask<Result<ReceiverOutcome>> SettleCanceledAsync(FindingClosure closure, NativeFactReference canceled,
        NativeFactReference source, ImmutableContentRef intentReference, IExecutionContext context, CancellationToken ct)
    {
        var (finding, intent, decision) = (closure.Finding!, closure.Intent!, closure.Decision!);
        var tenant = closure.TenantId;
        IReadOnlyList<AdmittedChild> children;
        try
        {
            children = await ImmutableSelectionManifests.ReadAsync<AdmittedChild>(content, tenant.ToString(),
                intent.AdmittedChildren, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The admitted action manifest cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        foreach (var child in children.OrderBy(item => FindingClosureEffects.ActionKey(tenant, decision.ProgramId,
                     finding.FindingId, item.ChildId), Badger.Features.Kernel.Services.StreamKeyOrder.Instance))
        {
            var action = new CorrectiveAction(tenant, decision.ProgramId, finding.FindingId, child.ChildId);
            var key = FindingClosureEffects.ActionKey(tenant, decision.ProgramId, finding.FindingId, child.ChildId);
            var settlementId = FindingClosureEffects.ReceiverCommandId(source.EventId,
                nameof(SettleCorrectiveActionFindingClosureUse), key, intent.Header.Episode);
            var settled = await bus.SendAsync(new SettleCorrectiveActionFindingClosureUse(settlementId, canceled,
                action.Stream, intent.Header.RootOperationId, (long)intent.ParentGeneration, null, intentReference,
                child.ChildId, finding.FindingId, decision.ProgramId, SourceUseSettlementDisposition.Canceled), context, ct)
                .ConfigureAwait(false);
            if (!settled.IsSuccess)
                return settled;
        }

        return SourceUseReceiverSupport.Applied(canceled);
    }
}
