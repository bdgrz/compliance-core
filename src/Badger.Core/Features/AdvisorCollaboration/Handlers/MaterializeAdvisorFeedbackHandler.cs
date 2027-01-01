using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AdvisorCollaboration.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Processes;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AdvisorCollaboration.Aggregates;
using Badger.Features.AdvisorCollaboration.Commands;
using Badger.Features.AdvisorCollaboration.Events;
using Badger.Features.AdvisorCollaboration.Readers;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.AdvisorCollaboration.Handlers;

/// <summary>
///     Materializes one admitted feedback contribution on its own thread at revision one. The frozen admission intent
///     is read from verified content and the admission that carries exactly that intent is found on the authoritative
///     handoff; nothing a command states is trusted until its owner confirms it. An exact replay returns the original
///     fact. An admission that is not visible yet is transient, a changed intent is a permanent conflict, and the
///     contribution is the admitted terms with the original actor and the admission instant, so the handoff is never
///     loaded again and a revoked or closed handoff still materializes what it admitted.
/// </summary>
public sealed class MaterializeAdvisorFeedbackHandler(IAggregateReader reader, IAggregateExecutor executor,
    AdvisorHandoffReader handoffs, IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<MaterializeAdvisorFeedback, ReceiverOutcome>
{
    const int MaximumAttempts = 4;

    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<MaterializeAdvisorFeedback> context,
        CancellationToken ct) => AdvisorFailures.ClassifyAsync(() => HandleCoreAsync(context, ct), ct);

    async ValueTask<Result<ReceiverOutcome>> HandleCoreAsync(IRequestContext<MaterializeAdvisorFeedback> context,
        CancellationToken ct)
    {
        var command = context.Request;
        if (command.CommandId == Uuid.Empty || command.OperationId == Uuid.Empty || command.FeedbackId == Uuid.Empty ||
            command.HandoffId == Uuid.Empty || command.ExpectedRevision is not (null or 0) ||
            !Uuid.TryParse(command.Target.Realm, CultureInfo.InvariantCulture, out var tenant))
            return SourceUseReceiverSupport.Permanent("The materialization names another operation, feedback or realm.");

        ChildAdmissionIntent intent;
        RecordAdvisorFeedback authored;
        try
        {
            intent = await AdvisorContent.ReadAsync<ChildAdmissionIntent>(content, tenant, command.Intent, ct)
                .ConfigureAwait(false);
            authored = await AdvisorContent.ReadAsync<RecordAdvisorFeedback>(content, tenant,
                intent.CanonicalAuthoredContent, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            ct.ThrowIfCancellationRequested();
            return SourceUseReceiverSupport.Transient($"The frozen admission cannot be verified: {exception.Message}");
        }
        catch (ImmutableContentIntegrityException exception)
        {
            ct.ThrowIfCancellationRequested();
            return SourceUseReceiverSupport.Permanent($"The frozen admission cannot be verified: {exception.Message}");
        }

        var target = new AdvisorFeedbackThread(tenant, authored.ProgramId, command.HandoffId, command.FeedbackId).Stream;
        var handoff = new AdvisorHandoff(tenant, authored.ProgramId, command.HandoffId).Stream;
        if (intent.ChildKind != AdmittedChildKind.AdvisorFeedback || intent.ChildId != command.FeedbackId ||
            intent.ParentId != command.HandoffId || intent.Header.RootOperationId != command.OperationId ||
            authored.FeedbackId != command.FeedbackId || authored.TenantId != tenant ||
            authored.HandoffId != command.HandoffId || command.Target != target || command.Source.Stream != handoff ||
            command.Generation != (long)intent.ParentGeneration)
            return SourceUseReceiverSupport.Permanent("The materialization differs from the frozen admission.");

        var parent = await reader.HydrateAsync(new AdvisorHandoff(tenant, authored.ProgramId, command.HandoffId), ct)
            .ConfigureAwait(false);
        if (await handoffs.FindFactAsync(parent, command.Source.EventId, ct).ConfigureAwait(false) is not AdvisorFeedbackAdmitted admitted)
            return SourceUseReceiverSupport.Transient("The feedback admission is not visible on its handoff yet.");
        if (admitted.Metadata.AggregateVersion != command.Source.AggregateVersion || admitted.Intent != command.Intent ||
            admitted.Operation.LogicalId != command.FeedbackId || admitted.Operation.RootOperationId != command.OperationId ||
            intent.Header != AdvisorContent.Header(admitted.Operation, admitted.Operation.AcceptedAt) ||
            intent.ParentGeneration != (ulong)admitted.Generation || intent.ParentAdmissionRevision != (ulong)admitted.Revision)
            return SourceUseReceiverSupport.Permanent("The source differs from the admission of this feedback.");

        var provenance = SourceUseReceiverSupport.Child(command.CommandId, nameof(MaterializeAdvisorFeedback),
            command.Source.EventId, intent.Header, target, clock.GetUtcNow());
        _ = await AdvisorFeedbackReader.ReadRecordedAsync(content, new AdvisorFeedbackRecorded(tenant,
            authored.ProgramId, command.HandoffId, command.FeedbackId, authored.RecordId, authored.RecordVersionId,
            authored.Kind, intent.Header.OriginalActor, intent.Header.AcceptedAt, provenance, command.Intent, null, null)
        { SelectedSource = authored.SelectedSource }, ct).ConfigureAwait(false);
        var binding = AcceptedOperationBinding.Of(provenance);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var current = await reader.HydrateAsync(new AdvisorFeedbackThread(tenant, authored.ProgramId,
                    command.HandoffId, command.FeedbackId, command.CommandId), ct).ConfigureAwait(false);
                if (Decide(current, binding) is { } early)
                    return early;
                var step = await executor.ExecuteAsync(new AdvisorFeedbackThread(tenant, authored.ProgramId,
                    command.HandoffId, command.FeedbackId, command.CommandId), thread =>
                    {
                        if (Decide(thread, binding) is { } decided)
                            return AggregateOutcome.Discard(Result<Decided>.Success(new Decided(decided)));
                        var raised = thread.Materialize(provenance, authored, intent.Header.OriginalActor,
                            intent.Header.AcceptedAt, command.Intent);
                        return raised.IsSuccess
                            ? AggregateOutcome.Commit(Result<Decided>.Success(new Decided(
                                SourceUseReceiverSupport.Applied(NativeFactReference.Of(thread.Stream, thread.Recorded!)))))
                            : AggregateOutcome.Discard(Result<Decided>.Failure(raised.Error!));
                    }, context, ct).ConfigureAwait(false);
                return step.IsSuccess ? step.Value!.Outcome : Result<ReceiverOutcome>.Failure(step.Error!);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // The thread changed concurrently; rehydrate and decide again.
            }
        }
    }

    /// <summary>An exact replay of this receiver command, or the permanent conflict of a thread materialized otherwise.</summary>
    static Result<ReceiverOutcome>? Decide(AdvisorFeedbackThread thread, AcceptedOperationBinding binding)
    {
        switch (thread.Acceptance.Decide(binding))
        {
            case NativeAcceptanceDecision.Replayed:
                return SourceUseReceiverSupport.Replayed(NativeFactReference.Of(thread.Stream, thread.Acceptance.SelectedFact!));
            case NativeAcceptanceDecision.Conflict:
                return Result<ReceiverOutcome>.Failure(AcceptedAppendResult.ConflictError);
        }

        return thread.IsMaterialized
            ? SourceUseReceiverSupport.Permanent("The advisor feedback was already materialized by another operation.")
            : default(Result<ReceiverOutcome>?);
    }

    sealed record Decided(Result<ReceiverOutcome> Outcome);
}
