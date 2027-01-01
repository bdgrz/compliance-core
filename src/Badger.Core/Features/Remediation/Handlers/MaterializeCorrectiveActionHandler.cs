using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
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
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Processes;
using Badger.Features.Remediation.History;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Remediation.Services;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Events;
namespace Badger.Features.Remediation.Handlers;

/// <summary>
///     Materializes one admitted corrective action on its own owner at revision one. The frozen admission intent is read
///     from verified content and the admission that carries exactly that intent is found on the authoritative finding;
///     nothing a command states is trusted until its owner confirms it. An exact replay returns the original fact. An
///     admission that is not visible yet is transient, a changed intent is a permanent conflict, and the action content
///     is the admitted terms with the original actor and the admission instant, so the finding is never loaded again.
/// </summary>
sealed class MaterializeCorrectiveActionHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, IDomainEventReader events)
    : IRequestHandler<MaterializeCorrectiveAction, ReceiverOutcome>
{
    const int MaximumAttempts = 4;

    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<MaterializeCorrectiveAction> context,
        CancellationToken ct)
    {
        var command = context.Request;
        if (command.CommandId == Uuid.Empty || command.OperationId == Uuid.Empty || command.ActionId == Uuid.Empty ||
            command.FindingId == Uuid.Empty || command.ExpectedRevision is not (null or 0) ||
            !Uuid.TryParse(command.Target.Realm, CultureInfo.InvariantCulture, out var tenant))
            return SourceUseReceiverSupport.Permanent("The materialization names another operation, action or realm.");

        try
        {
            if (await CorrectiveActionMaterializationReplay.ResolveAsync(events, command, tenant, ct).ConfigureAwait(false)
                is { } replay)
                return replay;
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The exact materialization replay cannot be verified: {error.Message}", error is ImmutableContentUnavailableException));
        }

        ChildAdmissionIntent intent;
        AddCorrectiveAction authored;
        try
        {
            intent = await FindingContent.ReadAsync<ChildAdmissionIntent>(content, tenant, command.Intent, ct)
                .ConfigureAwait(false);
            authored = await FindingContent.ReadAsync<AddCorrectiveAction>(content, tenant,
                intent.CanonicalAuthoredContent, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            return SourceUseReceiverSupport.Transient($"The frozen admission is not available yet: {exception.Message}");
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return SourceUseReceiverSupport.Permanent($"The frozen admission cannot be verified: {exception.Message}");
        }

        var target = new CorrectiveAction(tenant, authored.ProgramId, command.FindingId, command.ActionId).Stream;
        var finding = new FindingAggregate(tenant, authored.ProgramId, command.FindingId).Stream;
        if (intent.ChildKind != AdmittedChildKind.CorrectiveAction || intent.ChildId != command.ActionId ||
            intent.ParentId != command.FindingId || intent.Header.RootOperationId != command.OperationId ||
            authored.ActionId != command.ActionId || authored.TenantId != tenant || authored.FindingId != command.FindingId ||
            command.Target != target || command.Source.Stream != finding || command.Generation != (long)intent.ParentGeneration)
            return SourceUseReceiverSupport.Permanent("The materialization differs from the frozen admission.");

        var parent = await reader.HydrateAsync(new FindingAggregate(tenant, authored.ProgramId, command.FindingId), ct)
            .ConfigureAwait(false);
        var history = await FindingHistory.ReadAsync(events, parent, ct).ConfigureAwait(false);
        if (history.FactById(command.Source.EventId) is not CorrectiveActionAdmitted admitted)
            return SourceUseReceiverSupport.Transient("The action admission is not visible on its finding yet.");
        if (admitted.Metadata.AggregateVersion != command.Source.AggregateVersion || admitted.Intent != command.Intent ||
            admitted.Operation.LogicalId != command.ActionId || admitted.Operation.RootOperationId != command.OperationId)
            return SourceUseReceiverSupport.Permanent("The source differs from the admission of this action.");

        var view = new CorrectiveActionView(command.ActionId, authored.Description.Trim(), authored.OwnerMemberId,
            authored.DueOn, FindingStates.Open, intent.Header.OriginalActor, intent.Header.AcceptedAt, Revision: 1);
        var actionContent = await FindingContent.WriteDeterministicAsync(content, tenant, command.CommandId,
            FindingContent.ActionSchema, view, ct).ConfigureAwait(false);
        var provenance = FindingClosureEffects.Child(command.CommandId, nameof(MaterializeCorrectiveAction),
            command.Source.EventId, intent.Header, target, clock.GetUtcNow());
        var binding = AcceptedOperationBinding.Of(provenance);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var current = await reader.HydrateAsync(new CorrectiveAction(tenant, authored.ProgramId,
                    command.FindingId, command.ActionId, command.CommandId), ct).ConfigureAwait(false);
                if (Decide(current, binding) is { } early)
                    return early;
                var step = await executor.ExecuteAsync(new CorrectiveAction(tenant, authored.ProgramId, command.FindingId,
                    command.ActionId, command.CommandId), action =>
                    {
                        if (Decide(action, binding) is { } decided)
                            return AggregateOutcome.Discard(Result<Decided>.Success(new Decided(decided)));
                        var raised = action.Materialize(provenance, actionContent, command.Intent);
                        return raised.IsSuccess
                            ? AggregateOutcome.Commit(Result<Decided>.Success(new Decided(
                                SourceUseReceiverSupport.Applied(NativeFactReference.Of(action.Stream, action.Added!)))))
                            : AggregateOutcome.Discard(Result<Decided>.Failure(raised.Error!));
                    }, context, ct).ConfigureAwait(false);
                return step.IsSuccess ? step.Value!.Outcome : Result<ReceiverOutcome>.Failure(step.Error!);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // The action changed concurrently; rehydrate and decide again.
            }
        }
    }

    /// <summary>An exact replay of this receiver command, or the permanent conflict of an action materialized otherwise.</summary>
    static Result<ReceiverOutcome>? Decide(CorrectiveAction action, AcceptedOperationBinding binding)
    {
        switch (action.Acceptance.Decide(binding))
        {
            case NativeAcceptanceDecision.Replayed:
                return SourceUseReceiverSupport.Replayed(NativeFactReference.Of(action.Stream, action.Acceptance.SelectedFact!));
            case NativeAcceptanceDecision.Conflict:
                return Result<ReceiverOutcome>.Failure(AcceptedAppendResult.ConflictError);
        }

        return action.IsMaterialized
            ? SourceUseReceiverSupport.Permanent("The corrective action was already materialized by another operation.")
            : default(Result<ReceiverOutcome>?);
    }

    sealed record Decided(Result<ReceiverOutcome> Outcome);
}
