using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.AuditPopulations.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Events;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Services;

/// <summary>Immutable period bodies and compact native fact construction over exact prepared rules.</summary>
public static class TypeIIPeriodContent
{
    public const string StateSchema = "type-ii-period-state.v1";

    public static TypeIIPeriodAuthorityHeader Header(TypeIIPeriodView view)
    {
        var validation = view.CloseValidation;
        var approval = view.CloseApprovals.Count == 0 ? null : view.CloseApprovals[^1];
        var close = view.CloseSnapshots.Count == 0 ? null : view.CloseSnapshots[^1];
        return new TypeIIPeriodAuthorityHeader(view.TenantId, view.ProgramId, view.PeriodId, view.Revision,
            view.Status, view.ExaminationId, view.TypeIIPlanId, view.TypeIIPlanVersion, view.TypeIIPlanContentSha256,
            view.PeriodStart, view.PeriodEnd, view.OpeningSnapshotId, view.OpeningSnapshotSha256,
            view.ExpectedOccurrences.Count, ContentDigest.OfJson(view.ExpectedOccurrences),
            validation is null ? null : ContentDigest.OfJson(validation), validation?.Status, validation?.ValidatorMemberId, validation?.ValidatedAt,
            approval is null ? null : ContentDigest.OfJson(approval), approval?.ApprovedByMemberId, approval?.ApproverRole, approval?.ApprovedAt,
            view.CloseSnapshots.Count, close?.CloseSnapshotId, close?.Version,
            close is null ? null : ContentDigest.OfJson(close), close?.ActorMemberId, close?.ActorRole,
            close?.OriginalExpectedRevision, view.ActorMemberId, view.UpdatedAt);
    }

    public static async ValueTask<FrozenTypeIIPeriodMutation> FreezeAsync(IImmutableContentStore store,
        TypeIIPeriodView? before, TypeIIPeriodRules rules, OperationProvenance operation, CancellationToken ct)
    {
        var after = rules.Current ?? throw new InvalidOperationException("A period mutation requires its complete verified result.");
        var mutations = rules.PendingChanges;
        if (mutations.Count != 1)
            throw new InvalidOperationException("One native period append requires exactly one prepared rule mutation.");
        var body = await store.WriteJsonAsync(operation.Owner.Realm, Uuid.CreateVersion4(), StateSchema, after, ct).ConfigureAwait(false);
        var rule = mutations[0];
        var change = rule switch
        {
            ObservationPeriodStartedBody started => started.Change,
            ObservationPeriodAmendedBody amended => amended.Change,
            ObservationPeriodCloseProposedBody validation => validation.Change,
            DueControlOccurrencesGenerated => null,
            _ => await store.WriteJsonAsync(operation.Owner.Realm, Uuid.CreateVersion4(), TypeIIPeriodMutationContent.Schema,
                new TypeIIPeriodMutationContent(new DurableIntentHeader(operation.RootOperationId, operation.Owner,
                    operation.AffectedOwner, operation.ExpectedRevisionOwner, operation.Actor, operation.Episode,
                    operation.OriginalExpectedRevision, operation.AuthoredIntentSha256, operation.AcceptedAt),
                    operation.CommandKind, before is null ? null : ContentDigest.OfJson(before), body,
                    rule is TypeIIPeriodCloseAmendedBody amended ? amended.SourceProof : null), ct).ConfigureAwait(false),
        };
        return new FrozenTypeIIPeriodMutation(before, after, rule, body, change);
    }

    public static DomainEvent Fact(FrozenTypeIIPeriodMutation prepared, OperationProvenance operation,
        ImmutableContentRef? firstResponse, ImmutableContentRef operationResult, long sequence,
        ImmutableContentRef? calendarIntent = null)
    {
        var state = prepared.After;
        var header = Header(state);
        var current = prepared.CurrentContent;
        var change = prepared.Change;
        return prepared.RuleMutation switch
        {
            ObservationPeriodStartedBody started => new ObservationPeriodStarted(state.TenantId, state.PeriodId,
                state.Revision, started.ActorMemberId, change!, started.OccurredAt, operation, started.CalendarAuthorizationId,
                started.CalendarGeneration, firstResponse, operationResult, sequence, header, current),
            ObservationPeriodAmendedBody amended => new ObservationPeriodAmended(state.TenantId, state.PeriodId,
                state.Revision, amended.ActorMemberId, change!, amended.OccurredAt, operation, amended.CalendarAuthorizationId,
                amended.CalendarGeneration, firstResponse, operationResult, sequence, header, current),
            ObservationPeriodCloseProposedBody validation => new ObservationPeriodCloseProposed(state.TenantId, state.PeriodId,
                state.Revision, validation.ActorMemberId, change!, validation.OccurredAt, operation, firstResponse,
                operationResult, sequence, header, current),
            TypeIIPeriodCloseApprovedBody approved => new TypeIIPeriodCloseApproved(state.TenantId, state.PeriodId,
                state.Revision, approved.ActorMemberId, change!, approved.OccurredAt, operation, firstResponse,
                operationResult, sequence, header, current),
            ObservationPeriodCloseFrozenBody frozen => new ObservationPeriodCloseFrozen(state.TenantId, state.PeriodId,
                state.Revision, frozen.ActorMemberId, change!, frozen.OccurredAt, operation, frozen.CalendarAuthorizationId,
                frozen.CalendarGeneration, firstResponse, operationResult, sequence, header, current,
                calendarIntent ?? throw new InvalidOperationException("A close freeze requires the exact admitted calendar intent.")),
            TypeIIPeriodCloseAmendedBody amended => new TypeIIPeriodCloseAmended(state.TenantId, state.PeriodId,
                state.Revision, amended.ActorMemberId, change!, amended.OccurredAt, operation, firstResponse,
                operationResult, sequence, header, current),
            DueControlOccurrencesGenerated generated => generated with
            {
                NativeSequence = sequence,
                Header = header,
                CurrentContent = current,
                FirstResponse = firstResponse,
                OperationResult = operationResult,
            },
            _ => throw new InvalidOperationException("The period mutation has another native fact kind."),
        };
    }

    public static string Transition(DomainEvent value) => value switch
    {
        ObservationPeriodStarted => "start",
        ObservationPeriodAmended => "period_amendment",
        DueControlOccurrencesGenerated => "generation",
        ObservationPeriodCloseProposed => "validation",
        TypeIIPeriodCloseApproved => "approval",
        ObservationPeriodCloseFrozen => "freeze",
        TypeIIPeriodCloseAmended => "close_amendment",
        _ => throw new InvalidOperationException("The period mutation has another transition kind."),
    };

    public static bool SameGenerationState(TypeIIPeriodView before, TypeIIPeriodView after) =>
        after.Revision == before.Revision + 1 && ContentDigest.OfJson(before with { Revision = after.Revision }) == ContentDigest.OfJson(after);

}
