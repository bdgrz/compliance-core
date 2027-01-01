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
using Badger.Features.AuditPackages.Models;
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
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Processes;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Events;
using Badger.Features.Processes.Models;
using Badger.Features.Content.Persistence;
namespace Badger.Features.Operations.Handlers;

/// <summary>
///     Materializes one selected occurrence. The frozen creation intent is read from verified content and the
///     selection that carries exactly that intent is found on the authoritative period; the plan approval it names is
///     found on the authoritative plan line. Nothing a command states is trusted until its owner confirms it. An exact
///     replay returns the original fact; a window already materialized by another generator with the same terms is
///     the same occurrence; different terms for one window are a permanent conflict. A fact that is not visible yet is
///     transient.
/// </summary>
sealed class MaterializeControlOccurrenceHandler(IAggregateReader reader, IDomainEventReader events, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<MaterializeControlOccurrence, ReceiverOutcome>
{
    const int MaximumAttempts = 4;

    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<MaterializeControlOccurrence> context,
        CancellationToken ct)
    {
        var command = context.Request;
        if (command.CommandId == Uuid.Empty || command.OperationId == Uuid.Empty ||
            command.Generation != ControlOccurrenceFanOut.Generation || command.ExpectedRevision is not (null or 0) ||
            !command.BusinessWindow.IsValid ||
            !Uuid.TryParse(command.Target.Realm, CultureInfo.InvariantCulture, out var tenant))
            return SourceUseReceiverSupport.Permanent("The materialization names another generation, operation or realm.");
        var realm = command.Target.Realm;

        ControlOccurrenceCreationIntent intent;
        try
        {
            intent = await content.ReadJsonAsync<ControlOccurrenceCreationIntent>(realm, command.Intent, ct)
                .ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return ContentFailure("The frozen creation intent cannot be verified.", exception);
        }

        var canonical = ControlOccurrenceIdentity.Of(tenant, command.ProgramId, command.ControlId, command.BusinessWindow);
        var target = new ControlOccurrence(tenant, command.ProgramId, command.ControlId, canonical).Stream;
        if (intent.TenantId != tenant || intent.ProgramId != command.ProgramId || intent.ControlId != command.ControlId ||
            intent.Window != command.BusinessWindow || !intent.Window.IsValid || intent.OccurrenceId != canonical ||
            command.OccurrenceId != canonical || command.Target != target ||
            intent.Header.RootOperationId != command.OperationId)
            return SourceUseReceiverSupport.Permanent("The materialization differs from the frozen creation intent.");
        if (intent.Window is not ControlCalendarWindow window)
            return SourceUseReceiverSupport.Permanent("Only a calendar window is selected by a recurring period.");

        var source = await VerifySourceAsync(tenant, command, ct).ConfigureAwait(false);
        if (source is { } rejected)
            return rejected;
        var now = clock.GetUtcNow();
        var provenance = SourceUseReceiverSupport.Child(command.CommandId, nameof(MaterializeControlOccurrence),
            command.Source.EventId, intent.Header, target, now);
        var binding = AcceptedOperationBinding.Of(provenance);
        var acceptedOwner = await reader.HydrateAsync(new ControlOccurrence(tenant, command.ProgramId,
            command.ControlId, canonical, command.CommandId), ct).ConfigureAwait(false);
        if (Decide(acceptedOwner, binding, provenance) is { } accepted)
            return accepted;
        var planStream = new ControlOperatingPlan(tenant, command.ProgramId, command.ControlId).Stream;
        var plan = await reader.HydrateAsync(new ControlOperatingPlan(tenant, command.ProgramId, command.ControlId), ct)
            .ConfigureAwait(false);
        ControlOperatingPlanLine line;
        try
        {
            line = await ControlOperatingPlanLine.ReadAsync(plan, events, content, tenant, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return ContentFailure("The exact frozen plan history cannot be verified.", failure);
        }
        if (line.Find(intent.PlanVersionId) is not { } version ||
            !line.Approvals.TryGetValue(intent.PlanVersionId, out var approval))
            return SourceUseReceiverSupport.Transient("The approved plan version is not visible yet.");
        if (intent.PlanProof.Stream != planStream || intent.PlanProof.EventId != approval.Metadata!.EventId ||
            intent.PlanProof.AggregateVersion != approval.Metadata.AggregateVersion ||
            version.Status is not (ControlOperationStates.Approved or ControlOperationStates.Superseded) ||
            version.Owner != intent.Owner || version.BackupOwner != intent.BackupOwner ||
            version.ReviewerMemberId != intent.ReviewerMemberId || version.ControlId != command.ControlId ||
            version.Cadence.Kind != ControlCadenceSchedule.Recurring || window.From < version.EffectiveFrom)
            return SourceUseReceiverSupport.Permanent("The creation intent differs from its approved plan version.");

        var periodEnd = window.UntilExclusive.AddDays(-1);
        var terms = new ControlOccurrenceTerms(ControlOperationStates.Expected, version.ControlVersionId,
            version.PlanVersionId, window.From, periodEnd, periodEnd.AddDays(version.Cadence.DueWithinDays ?? 0), null,
            (line.Current ?? version).Owner, intent.Header.OriginalActor, now, window);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var current = await reader.HydrateAsync(new ControlOccurrence(tenant, command.ProgramId,
                    command.ControlId, canonical, command.CommandId), ct).ConfigureAwait(false);
                if (Decide(current, binding, provenance) is { } early)
                    return early;
                if (current.Opened is { } existing)
                    return await SameTermsAsync(existing, intent, current.Stream, ct).ConfigureAwait(false);

                var step = await executor.ExecuteAsync(new ControlOccurrence(tenant, command.ProgramId,
                    command.ControlId, canonical, command.CommandId), occurrence =>
                    {
                        if (Decide(occurrence, binding, provenance) is { } decided)
                            return AggregateOutcome.Discard(Result<Decided>.Success(new Decided(decided)));
                        if (occurrence.Opened is not null)
                            return AggregateOutcome.Discard(Result<Decided>.Success(new Decided(
                                SourceUseReceiverSupport.Transient(
                                    "The occurrence was materialized concurrently; the replay is decided again."))));
                        var raised = occurrence.Materialize(provenance, terms, command.Intent);
                        return raised.IsSuccess
                            ? AggregateOutcome.Commit(Result<Decided>.Success(new Decided(
                                SourceUseReceiverSupport.Applied(Fact(occurrence.Stream, occurrence.Opened!)))))
                            : AggregateOutcome.Discard(Result<Decided>.Failure(raised.Error!));
                    }, context, ct).ConfigureAwait(false);
                return step.IsSuccess ? step.Value!.Outcome : Result<ReceiverOutcome>.Failure(step.Error!);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // The occurrence changed concurrently; rehydrate and decide again, including against another generator.
            }
        }
    }

    /// <summary>An exact replay of this receiver command, or its conflict with different accepted intent.</summary>
    static Result<ReceiverOutcome>? Decide(ControlOccurrence occurrence, AcceptedOperationBinding binding,
        OperationProvenance candidate)
    {
        switch (occurrence.Acceptance.Decide(binding))
        {
            case NativeAcceptanceDecision.Conflict:
                return Result<ReceiverOutcome>.Failure(AcceptedAppendResult.ConflictError);
            case NativeAcceptanceDecision.Replayed:
                var selected = occurrence.Acceptance.SelectedProvenance!;
                if (selected.RootOperationId != candidate.RootOperationId ||
                    selected.CausationEventId != candidate.CausationEventId ||
                    (selected.FirstOwner ?? selected.Owner) != (candidate.FirstOwner ?? candidate.Owner))
                    return Result<ReceiverOutcome>.Failure(AcceptedAppendResult.ConflictError);
                return SourceUseReceiverSupport.Replayed(Fact(occurrence.Stream, occurrence.Acceptance.SelectedFact!));
            default:
                return null;
        }
    }

    /// <summary>The selection that carries exactly this intent must be found on the authoritative period.</summary>
    async ValueTask<Result<ReceiverOutcome>?> VerifySourceAsync(Uuid tenant, MaterializeControlOccurrence command,
        CancellationToken ct)
    {
        var source = command.Source;
        if (source.Stream.Realm != command.Target.Realm || source.Stream.Area != TypeIIPeriod.Area ||
            !Uuid.TryParse(source.Stream.Resource, CultureInfo.InvariantCulture, out var periodId))
            return SourceUseReceiverSupport.Permanent("The source is not a Type II period selection.");
        var period = await reader.HydrateAsync(new TypeIIPeriod(tenant, command.ProgramId, periodId, selectedEventId: source.EventId), ct)
            .ConfigureAwait(false);
        if (period.FactById(source.EventId) is not DueControlOccurrencesGenerated selected)
            return SourceUseReceiverSupport.Transient("The occurrence selection is not visible on its period yet.");
        if (selected.Metadata!.AggregateVersion != source.AggregateVersion ||
            selected.Operation.RootOperationId != command.OperationId)
            return SourceUseReceiverSupport.Permanent("The source differs from the selection of this operation.");
        try
        {
            var manifest = await content.ReadJsonAsync<ControlOccurrenceSelectionManifest>(command.Target.Realm,
                selected.CreationIntentManifest, ct).ConfigureAwait(false);
            return manifest.Selections.Any(selection => selection.OccurrenceId == command.OccurrenceId &&
                                                        selection.Intent == command.Intent)
                ? default(Result<ReceiverOutcome>?)
                : SourceUseReceiverSupport.Permanent("The selection does not carry this occurrence and intent.");
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return ContentFailure("The exact selection manifest cannot be verified.", exception);
        }
    }

    async Task<Result<ReceiverOutcome>> SameTermsAsync(ControlOccurrenceOpened existing,
        ControlOccurrenceCreationIntent intent, EventStreamAddress stream, CancellationToken ct)
    {
        try
        {
            var materialized = await content.ReadJsonAsync<ControlOccurrenceCreationIntent>(stream.Realm,
                existing.CreationIntent, ct).ConfigureAwait(false);
            return materialized.SameTermsAs(intent)
                ? SourceUseReceiverSupport.Replayed(Fact(stream, existing))
                : SourceUseReceiverSupport.Permanent(
                    "The business window is already materialized with different frozen terms.");
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return ContentFailure("The materialized creation intent cannot be verified.", exception);
        }
    }

    static Result<ReceiverOutcome> ContentFailure(string message, ImmutableContentIntegrityException failure) =>
        Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict, message,
            failure is ImmutableContentUnavailableException));

    static NativeFactReference Fact(EventStreamAddress stream, DomainEvent fact) => NativeFactReference.Of(stream, fact);

    sealed record Decided(Result<ReceiverOutcome> Outcome);
}
