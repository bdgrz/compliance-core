using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Evaluations.History;

/// <summary>Verifies complete evaluation history outside compact command authority at its exact native cut.</summary>
public static class ControlEvaluationHistory
{
    public static async Task<IReadOnlyList<DomainEvent>> ReadAsync(IDomainEventReader events,
        ControlEvaluation owner, CancellationToken ct = default)
    {
        var facts = await NativeOwnerHistory.ReadAsync<DomainEvent>(events, owner, ct).ConfigureAwait(false);
        var operations = new HashSet<Uuid>();
        var digest = EvaluationReplayDigest.Empty;
        var lifecycle = string.Empty;
        long revision = 0;
        var selectedSeen = false;
        foreach (var fact in facts)
        {
            if (fact is not INativeOperationFact native || !operations.Add(native.Operation.LogicalId) ||
                native.FirstResponse is null ||
                native.Operation.Actor is not { Kind: "member" } actor ||
                !Uuid.TryParse(actor.Id, CultureInfo.InvariantCulture, out var actorId) || actorId == Uuid.Empty)
                throw Invalid("The evaluation history repeats an operation or has no original member/result binding.");
            digest = EvaluationReplayDigest.Append(digest, fact);
            if (native.Operation.LogicalId == owner.Acceptance.SelectedLogicalId)
            {
                selectedSeen = true;
                if (owner.Acceptance.SelectedFact is not { } selected || selected.GetType() != fact.GetType() ||
                    !selected.Equals(fact) || selected.Metadata != fact.Metadata)
                    throw Invalid("The selected evaluation fact differs from its complete original payload and metadata.");
            }
            bool valid;
            switch (fact)
            {
                case ControlEvaluationStarted started:
                    valid = revision == 0 && Scope(started.TenantId, started.ProgramId, started.ControlId,
                        started.EvaluationId, started.Revision) && started.Operation.LogicalId == owner.Id &&
                        started.EvaluatorMemberId == actorId && started.StartedBy == native.Operation.Actor &&
                        started.StartedAt == native.Operation.AcceptedAt &&
                        NativeOwnerHistory.IsOwnRoot(owner, native.Operation, nameof(StartControlEvaluation), null);
                    lifecycle = ControlEvaluationStates.InProgress;
                    break;
                case ControlEvaluationStepRecorded step:
                    valid = Scope(step.TenantId, step.ProgramId, step.ControlId, step.EvaluationId, step.Revision) &&
                        Work(nameof(RecordControlEvaluationStep));
                    break;
                case ControlEvaluationDeviationDisposed disposition:
                    valid = Scope(disposition.TenantId, disposition.ProgramId, disposition.ControlId,
                        disposition.EvaluationId, disposition.Revision) && Work(nameof(DisposeControlEvaluationDeviation));
                    break;
                case ControlEvaluationSubmitted submission:
                    valid = Scope(submission.TenantId, submission.ProgramId, submission.ControlId,
                        submission.EvaluationId, submission.Revision) && Work(nameof(SubmitControlEvaluation));
                    lifecycle = ControlEvaluationStates.Submitted;
                    break;
                case ControlEvaluationReviewed review:
                    valid = Scope(review.TenantId, review.ProgramId, review.ControlId, review.EvaluationId,
                        review.Revision) && lifecycle == ControlEvaluationStates.Submitted &&
                        review.Decision is "accepted" or "rejected" or "changes_requested" &&
                        NativeOwnerHistory.IsOwnRoot(owner, native.Operation, nameof(ReviewControlEvaluation), (ulong)revision);
                    lifecycle = review.Decision == ControlEvaluationStates.Accepted
                        ? ControlEvaluationStates.Accepted : ControlEvaluationStates.InProgress;
                    break;
                case ControlEvaluationCancelled cancellation:
                    valid = Scope(cancellation.TenantId, cancellation.ProgramId, cancellation.ControlId,
                        cancellation.EvaluationId, cancellation.Revision) &&
                        lifecycle is ControlEvaluationStates.InProgress or ControlEvaluationStates.Submitted &&
                        NativeOwnerHistory.IsOwnRoot(owner, native.Operation, nameof(CancelControlEvaluation), (ulong)revision);
                    lifecycle = ControlEvaluationStates.Cancelled;
                    break;
                default:
                    valid = false;
                    break;
            }
            if (!valid)
                throw Invalid("The evaluation history has another scope, lifecycle, revision or original root binding.");
            revision++;

            bool Work(string command) => lifecycle == ControlEvaluationStates.InProgress &&
                NativeOwnerHistory.IsOwnRoot(owner, native.Operation, command, (ulong)revision);
            bool Scope(Uuid tenant, Uuid program, Uuid control, Uuid evaluation, long next) =>
                tenant == owner.TenantId && program == owner.ProgramId && control == owner.ControlId &&
                evaluation == owner.Id && next == revision + 1;
        }
        if (revision != owner.Revision || lifecycle != owner.Lifecycle ||
            selectedSeen != (owner.Acceptance.SelectedFact is not null) ||
            (facts.Count == 0) != (owner.Latest is null))
            throw Invalid("The complete evaluation history differs from compact command authority.");
        owner.ReplayCut.Confirm(owner, digest);
        ct.ThrowIfCancellationRequested();
        return facts;
    }

    static ImmutableContentIntegrityException Invalid(string message) => new(message);
}
