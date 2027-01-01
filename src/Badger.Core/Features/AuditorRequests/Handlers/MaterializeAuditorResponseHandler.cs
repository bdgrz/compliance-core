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
using Badger.Features.AuditorRequests.Rules;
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
using Badger.Features.AttestRecords.Commands;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Commands;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
namespace Badger.Features.AuditorRequests.Handlers;

/// <summary>
///     Materializes one admitted response draft on its own owner at revision one. The frozen admission intent is read from
///     verified content and the admission that carries exactly that intent is found on the authoritative request; nothing
///     a command states is trusted until its owner confirms it. An exact replay returns the original fact, an admission
///     that is not visible yet is transient, a changed intent is a permanent conflict, and the request is never loaded for
///     live state, so a request that already resolved does not lose an admitted response.
/// </summary>
sealed class MaterializeAuditorResponseHandler(IAggregateReader reader, IAggregateExecutor executor, IDomainEventReader events,
    IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<MaterializeAuditorResponse, ReceiverOutcome>
{
    const int MaximumAttempts = 4;

    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<MaterializeAuditorResponse> context,
        CancellationToken ct)
    {
        var command = context.Request;
        if (command.CommandId == Uuid.Empty || command.OperationId == Uuid.Empty || command.RequestId == Uuid.Empty ||
            command.ResponseId == Uuid.Empty || command.ExpectedRevision is not (null or 0) ||
            !Uuid.TryParse(command.Target.Realm, CultureInfo.InvariantCulture, out var tenant))
            return SourceUseReceiverSupport.Permanent("The materialization names another operation, response or realm.");

        try
        {
            if (await AuditorChildMaterializationReplay.ResolveAsync(events, command.Source, command.Target, tenant,
                command.RequestId, command.ResponseId, command.CommandId, command.OperationId, command.Generation,
                command.Intent, AdmittedRequestChildKind.Response, ct).ConfigureAwait(false) is { } replay)
                return replay;
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The exact child materialization cannot be verified: {error.Message}", error is ImmutableContentUnavailableException));
        }

        ChildAdmissionIntent intent;
        AuditorResponseDraftContent authored;
        try
        {
            intent = await AuditorContent.ReadAsync<ChildAdmissionIntent>(content, tenant, command.Intent, ct)
                .ConfigureAwait(false);
            authored = await AuditorContent.ReadAsync<AuditorResponseDraftContent>(content, tenant,
                intent.CanonicalAuthoredContent, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            return SourceUseReceiverSupport.Transient($"The frozen admission cannot be verified: {exception.Message}");
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return SourceUseReceiverSupport.Permanent($"The frozen admission cannot be verified: {exception.Message}");
        }

        var target = new AuditorResponse(tenant, authored.ProgramId, command.RequestId, command.ResponseId).Stream;
        var parent = new AuditorRequest(tenant, authored.ProgramId, command.RequestId).Stream;
        if (intent.ChildKind != AdmittedChildKind.AuditorResponse || intent.ChildId != command.ResponseId ||
            intent.ParentId != command.RequestId || intent.Header.RootOperationId != command.OperationId ||
            authored.ResponseId != command.ResponseId || authored.RequestId != command.RequestId ||
            command.Target != target || command.Source.Stream != parent || command.Generation != (long)intent.ParentGeneration)
            return SourceUseReceiverSupport.Permanent("The materialization differs from the frozen admission.");

        var admitted = await AdmittedChildVerifier.VerifyAsync<AuditorResponseAdmitted>(reader, events, content, tenant,
            authored.ProgramId, command.RequestId, command.Source, command.Intent, command.OperationId,
            command.ResponseId, fact => fact.Intent, ct).ConfigureAwait(false);
        if (!admitted.IsSuccess)
            return Result<ReceiverOutcome>.Failure(admitted.Error!);
        if (!AdmittedChildVerifier.HeaderMatches(admitted.Value!.Operation, intent.Header) ||
            admitted.Value.Generation != (long)intent.ParentGeneration || (ulong)admitted.Value.Revision != intent.ParentAdmissionRevision)
            return SourceUseReceiverSupport.Permanent("The frozen header differs from the exact native admission.");
        if (authored.AuthorMemberId.ToString() != intent.Header.OriginalActor.Id || authored.At != intent.Header.AcceptedAt)
            return SourceUseReceiverSupport.Permanent("The admitted draft differs from its native author or acceptance time.");

        var provenance = AuditorRequestResolutionEffects.Child(command.CommandId, nameof(MaterializeAuditorResponse),
            command.Source.EventId, intent.Header, target, clock.GetUtcNow());
        var binding = AcceptedOperationBinding.Of(provenance);
        var result = await AuditorContent.UnitResultAsync(content, tenant, command.OperationId, ct).ConfigureAwait(false);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var current = await reader.HydrateAsync(Open(tenant, authored.ProgramId, command), ct).ConfigureAwait(false);
                if (Decide(current, binding) is { } early)
                    return early;
                var step = await executor.ExecuteAsync(Open(tenant, authored.ProgramId, command), owner =>
                    {
                        if (Decide(owner, binding) is { } decided)
                            return AggregateOutcome.Discard(Result<Decided>.Success(new Decided(decided)));
                        var raised = owner.Materialize(provenance, command.Intent, authored.AuthorMemberId,
                            intent.Header.AcceptedAt, result);
                        return raised.IsSuccess
                            ? AggregateOutcome.Commit(Result<Decided>.Success(new Decided(
                                SourceUseReceiverSupport.Applied(NativeFactReference.Of(owner.Stream, owner.Created!)))))
                            : AggregateOutcome.Discard(Result<Decided>.Failure(raised.Error!));
                    }, context, ct).ConfigureAwait(false);
                return step.IsSuccess ? step.Value!.Outcome : Result<ReceiverOutcome>.Failure(step.Error!);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // The response changed concurrently; rehydrate and decide again.
            }
        }
    }

    static AuditorResponse Open(Uuid tenant, Uuid program, MaterializeAuditorResponse command) =>
        new(tenant, program, command.RequestId, command.ResponseId, command.CommandId);

    /// <summary>An exact replay of this receiver command, or the permanent conflict of a response materialized otherwise.</summary>
    static Result<ReceiverOutcome>? Decide(AuditorResponse owner, AcceptedOperationBinding binding)
    {
        switch (owner.Acceptance.Decide(binding))
        {
            case NativeAcceptanceDecision.Replayed:
                return SourceUseReceiverSupport.Replayed(NativeFactReference.Of(owner.Stream, owner.Acceptance.SelectedFact!));
            case NativeAcceptanceDecision.Conflict:
                return Result<ReceiverOutcome>.Failure(AcceptedAppendResult.ConflictError);
        }

        return owner.IsMaterialized
            ? SourceUseReceiverSupport.Permanent("The auditor response was already materialized by another operation.")
            : default(Result<ReceiverOutcome>?);
    }

    sealed record Decided(Result<ReceiverOutcome> Outcome);
}
