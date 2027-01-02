using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Evaluations.Events;
using Badger.Features.Evaluations.Models;
using Badger.Features.Providers.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Evaluations.Services;

/// <summary>Folds the facts of one evaluation stream into its working state, reading each fact's immutable content.</summary>
static class ControlEvaluationFold
{
    /// <summary>The state after every fact in order, or null when the stream holds no start.</summary>
    public static async Task<ControlEvaluationState?> ReadAsync(IEnumerable<DomainEvent> facts,
        IImmutableContentStore content, Uuid tenantId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ControlEvaluationState? state = null;
        foreach (var fact in facts)
            state = await ApplyAsync(state, fact, content, tenantId, ct).ConfigureAwait(false);
        return state;
    }

    /// <summary>Folds one fact into the state; a start creates it.</summary>
    public static async Task<ControlEvaluationState?> ApplyAsync(ControlEvaluationState? state, DomainEvent fact,
        IImmutableContentStore content, Uuid tenantId, CancellationToken ct)
    {
        switch (fact)
        {
            case ControlEvaluationStarted started:
                var steps = await NativeContent.ReadAsync<IReadOnlyList<EvaluationProcedureStep>>(content, tenantId,
                    started.StepsManifest, ct).ConfigureAwait(false);
                var retested = await NativeContent.ReadAsync<IReadOnlyList<Uuid>>(content, tenantId,
                    started.RetestOfDeviationIdsManifest, ct).ConfigureAwait(false);
                return new ControlEvaluationState(started.TenantId, started.ProgramId, started.ControlId,
                    started.EvaluationId, started.ControlVersionId, started.PlanVersionId, started.PlanVersion, steps,
                    started.EvaluatorMemberId, started.StartedBy, started.StartedAt, started.RetestOfEvaluationId,
                    retested, started.RetestPredecessor, started.Revision);
            case ControlEvaluationStepRecorded recorded:
                var current = Require(state);
                current.RecordStep(recorded.Revision, recorded.StepId,
                    await NativeContent.ReadAsync<EvaluationStepResultView>(content, tenantId, recorded.ResultContent, ct)
                        .ConfigureAwait(false),
                    recorded.DeviationContent is { } deviationContent
                        ? await NativeContent.ReadAsync<EvaluationDeviationView>(content, tenantId, deviationContent, ct)
                            .ConfigureAwait(false)
                        : null);
                return current;
            case ControlEvaluationDeviationDisposed disposed:
                current = Require(state);
                current.DisposeDeviation(disposed.Revision, disposed.DeviationId, disposed.Disposition,
                    disposed.Rationale, disposed.WaiverId);
                return current;
            case ControlEvaluationSubmitted submitted:
                current = Require(state);
                current.Submit(submitted.Revision, await NativeContent.ReadAsync<EvaluationSubmissionView>(content,
                    tenantId, submitted.SubmissionContent, ct).ConfigureAwait(false));
                return current;
            case ControlEvaluationReviewed reviewed:
                current = Require(state);
                current.Review(reviewed.Revision, await NativeContent.ReadAsync<ControlEvaluationReviewView>(content,
                    tenantId, reviewed.ReviewContent, ct).ConfigureAwait(false));
                if (reviewed.Decision == ControlEvaluationStates.Accepted)
                    current.AcceptingFact = (reviewed.Metadata!.EventId, reviewed.Metadata.AggregateVersion);
                return current;
            case ControlEvaluationCancelled cancelled:
                current = Require(state);
                current.Cancel(cancelled.Revision, cancelled.Rationale);
                return current;
            default:
                throw new ArgumentException("The fact is not a control evaluation fact.", nameof(fact));
        }
    }

    static ControlEvaluationState Require(ControlEvaluationState? state) =>
        state ?? throw new InvalidOperationException("An evaluation fact cannot precede its start.");
}
