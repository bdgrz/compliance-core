using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Processes;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.SourceUse.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     Commits the permanent practice wall of one reserved subject. The source is verified to be the irreversible
///     authorization of the engagement owner, so no commitment is ever made while any subject reservation can still
///     fail, and the exact active reservation of the operation must be held. The commitment survives every later
///     outcome: nothing in this owner removes it.
/// </summary>
sealed class CommitPracticeIndependenceHandler(IAggregateExecutor executor, TimeProvider clock,
    EngagementAcceptanceVerifier verifier, IAggregateReader reader, IImmutableContentStore content)
    : IRequestHandler<CommitPracticeIndependence, ReceiverOutcome>
{
    const int MaximumAttempts = 4;

    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<CommitPracticeIndependence> context,
        CancellationToken ct)
    {
        var command = context.Request;
        if (command.CommandId == Uuid.Empty || command.OperationId == Uuid.Empty ||
            command.Generation != EngagementAcceptanceEffects.Generation)
            return SourceUseReceiverSupport.Permanent("The commitment names another operation or generation.");
        var loaded = await verifier.LoadAsync(command.Source, command.Intent, command.OperationId, Uuid.Empty,
            command.CommandId, ct, OperationSource.Authorization).ConfigureAwait(false);
        if (loaded.Error is not null)
            return Result<ReceiverOutcome>.Failure(loaded.Error);
        var (owner, intent) = (loaded.Owner!, loaded.Intent!);
        var subject = loaded.Subjects!.SingleOrDefault(item => item.Stream == command.Target);
        if (subject is null || subject.Kind != command.SubjectKind || subject.SubjectId != command.SubjectId ||
            subject.Practice != command.Practice)
            return SourceUseReceiverSupport.Permanent("The commitment differs from the frozen practice subject.");

        var tenantId = EngagementIndependenceIntent.TenantOf(intent.Header);
        var engagementId = Uuid.Parse(owner.Stream.Resource, CultureInfo.InvariantCulture);
        var provenance = EngagementAcceptanceEffects.Child(command.CommandId, nameof(CommitPracticeIndependence),
            command.Source.EventId, intent, command.Target, clock.GetUtcNow());
        var binding = AcceptedOperationBinding.Of(provenance);
        var key = EngagementAcceptanceEffects.UseKey(command.OperationId, owner.Stream, command.Target);
        Result<ReceiverOutcome>? Decide(PracticeIndependenceCommitment target)
        {
            switch (target.Acceptance.Decide(binding))
            {
                case NativeAcceptanceDecision.Replayed:
                    return SourceUseReceiverSupport.Replayed(NativeFactReference.Of(target.Stream, target.Acceptance.SelectedFact!));
                case NativeAcceptanceDecision.Conflict:
                    return Result<ReceiverOutcome>.Failure(AcceptedAppendResult.ConflictError);
            }
            if (target.CommitmentOf(key) is not { } existing)
                return null;
            return existing.Intent == command.Intent && existing.Practice == command.Practice && existing.EngagementId == engagementId
                ? SourceUseReceiverSupport.Replayed(NativeFactReference.Of(target.Stream, existing))
                : SourceUseReceiverSupport.Permanent("The permanent commitment differs from the exact frozen authorization.");
        }
        var prepared = await NativeReceiverPreparation.PrepareAsync<PracticeIndependenceCommitment, PreparedCut>(reader,
            () => new PracticeIndependenceCommitment(tenantId, subject.Kind, subject.SubjectId,
                command.CommandId, selectedReservation: key).ForSourceUses(key), Decide,
            async (target, token) =>
            {
                if (target.Uses.Find(key) is not { IsActive: true, GrantFact: PracticeIndependenceReserved grant })
                    return Result<PreparedCut>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "The exact live practice reservation is not visible yet.", true));
                if (grant.Intent.Schema != SourceUseAuthorizationIntent.Schema)
                    return Result<PreparedCut>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "The live practice grant has another source-use schema."));
                var frozen = await content.ReadJsonAsync<SourceUseAuthorizationIntent>(command.Target.Realm, grant.Intent, token)
                    .ConfigureAwait(false);
                if (frozen.Header != intent.Header ||
                    frozen.ParentIntent != command.Intent || frozen.Reservation != key || frozen.Grant is not null ||
                    frozen.Disposition is not null || frozen.Requirement is null || frozen.Requirement.SourceOwner != command.Target ||
                    frozen.Requirement.Purpose != SourceUsePurpose.ActualStaffAssignment ||
                    frozen.Requirement.ContentEvent != new NativeFactReference(command.Target, Uuid.Empty, 0) ||
                    frozen.Requirement.ResourceRevision != 0 || frozen.Requirement.RequiredFacts is null ||
                    frozen.Requirement.RequiredFacts.Schema != PracticeSubjectIntent.Schema)
                    return Result<PreparedCut>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "The live practice grant is not the exact authorization's source-use envelope."));
                var frozenSubject = await content.ReadJsonAsync<PracticeSubjectIntent>(command.Target.Realm,
                    frozen.Requirement.RequiredFacts, token).ConfigureAwait(false);
                if (frozenSubject != subject)
                    return Result<PreparedCut>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "The live practice grant names another frozen subject or practice."));
                return Result<PreparedCut>.Success(new PreparedCut(target.Version, target.CommittedStreamPosition,
                    target.ReplayCut.Digest));
            }, ct).ConfigureAwait(false);
        if (!prepared.IsSuccess)
            return Result<ReceiverOutcome>.Failure(prepared.Error!);
        if (prepared.Value!.Outcome is { } known)
            return known;
        var cut = prepared.Value.Value!;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var step = await executor.ExecuteAsync(new PracticeIndependenceCommitment(tenantId, subject.Kind,
                    subject.SubjectId, command.CommandId, selectedReservation: key), fresh =>
                    {
                        switch (fresh.Acceptance.Decide(binding))
                        {
                            case NativeAcceptanceDecision.Replayed:
                                return AggregateOutcome.Discard(Result<Step>.Success(
                                    new Step(NativeFactReference.Of(fresh.Stream, fresh.Acceptance.SelectedFact!), false)));
                            case NativeAcceptanceDecision.Conflict:
                                return AggregateOutcome.Discard(Result<Step>.Failure(AcceptedAppendResult.ConflictError));
                        }

                        if (fresh.CommitmentOf(key) is { } existing)
                            return existing.Intent == command.Intent && existing.Practice == command.Practice && existing.EngagementId == engagementId
                                ? AggregateOutcome.Discard(Result<Step>.Success(new Step(NativeFactReference.Of(fresh.Stream, existing), false)))
                                : AggregateOutcome.Discard(Result<Step>.Failure(new RequestError(RequestErrorKind.Conflict,
                                    "The permanent commitment differs from the exact frozen authorization.")));
                        if ((fresh.Version, fresh.CommittedStreamPosition, fresh.ReplayCut.Digest) !=
                            (cut.Version, cut.Position, cut.Digest))
                            return AggregateOutcome.Discard(Result<Step>.Failure(new RequestError(RequestErrorKind.Conflict,
                                "The prepared practice reservation prefix changed before commitment.", true)));
                        var committed = fresh.Commit(provenance, command.Intent, command.Generation, command.Practice,
                            engagementId);
                        return committed.IsSuccess
                            ? AggregateOutcome.Commit(Result<Step>.Success(new Step(
                                NativeFactReference.Of(fresh.Stream, fresh.Acceptance.SelectedFact!), true)))
                            : AggregateOutcome.Discard(Result<Step>.Failure(committed.Error!));
                    }, context, ct).ConfigureAwait(false);
                if (!step.IsSuccess)
                    return Result<ReceiverOutcome>.Failure(step.Error!);
                return step.Value!.Applied
                    ? SourceUseReceiverSupport.Applied(step.Value.Fact)
                    : SourceUseReceiverSupport.Replayed(step.Value.Fact);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // The owner changed concurrently; rehydrate and decide again.
            }
        }
    }

    sealed record PreparedCut(ulong Version, ulong Position, string Digest);

    sealed record Step(NativeFactReference Fact, bool Applied);
}
