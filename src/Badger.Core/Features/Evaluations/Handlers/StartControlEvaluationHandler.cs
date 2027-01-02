using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Evaluations.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evaluations.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Controls.Readers;
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Workforce.Aggregates;
namespace Badger.Features.Evaluations.Handlers;

/// <summary>
///     Starts an evaluation of the control version effective today as a stream of its own. The control owner may
///     evaluate their own control (M0-D13); otherwise a program manager evaluates. A retest requires the exact
///     accepting review of its predecessor, which is only read: the predecessor is never written. The id of a retest
///     derives from its predecessor and attempt, so competing starts append to one stream and only one commits. The
///     evaluation id is the logical operation identity, so an exact retry returns the original view.
/// </summary>
public sealed class StartControlEvaluationHandler(NativeOperationExecutor operations,
    ControlEvaluationReader evaluations, IAggregateReader reader, IDomainEventReader events, ControlReader controlSources, OperatingAuthority authority,
    IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<StartControlEvaluation, ControlEvaluationView>
{
    const string CommandKind = "StartControlEvaluation";

    public ValueTask<Result<ControlEvaluationView>> HandleAsync(
        IRequestContext<StartControlEvaluation> context, CancellationToken ct) =>
        ControlSourceFailures.ClassifyAsync(() => HandleCoreAsync(context, ct));

    async ValueTask<Result<ControlEvaluationView>> HandleCoreAsync(
        IRequestContext<StartControlEvaluation> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.EvaluationId == Uuid.Empty || request.ControlId == Uuid.Empty ||
            request.PlanVersionId == Uuid.Empty)
            return Failure(RequestErrorKind.Validation,
                "An evaluation requires an evaluation id, a control and an exact plan version.");

        var actor = OperationsActor.From(context.Actor, request.TenantId);
        var member = ActorReference.ForMember(actor.MemberId, actor.Display);
        var now = clock.GetUtcNow();
        var stream = new ControlEvaluation(request.TenantId, request.EvaluationId).Stream;
        var provenance = RootOperation.Provenance(request.EvaluationId, CommandKind, stream, member, null,
            AuthoredIntentDigest.Compute(request), now);
        var binding = AcceptedOperationBinding.Of(provenance);

        EvaluationPreparedCut? preparedCut = null;
        FirstResponseDescriptor? response = null;
        ImmutableContentRef? result = null;
        ImmutableContentRef? steps = null;
        ImmutableContentRef? retestIds = null;
        NativeFactReference? predecessorProof = null;
        Uuid controlVersionId = default;
        Uuid planVersionId = default;
        long planVersion = 0;

        var outcome = await operations.ExecuteAsync(new NativeOperation<ControlEvaluation>(binding,
            () => new ControlEvaluation(request.TenantId, request.EvaluationId, request.EvaluationId),
            owner => owner.Acceptance, async (owner, token) =>
            {
                if (owner.Started is not null)
                    return PrepareFailure(RequestErrorKind.Conflict, "The evaluation id already identifies another evaluation.");
                var control = await ControlOperationsSource.LoadControlAsync(controlSources, request.TenantId, request.ProgramId,
                    request.ControlId, token).ConfigureAwait(false);
                if (control is null)
                    return Result<FirstResponseDescriptor>.Failure(ControlOperationsSource.ControlNotFound());
                if (control.EffectiveVersion(DateOnly.FromDateTime(now.UtcDateTime)) is not { } version)
                    return PrepareFailure(RequestErrorKind.Conflict,
                        "The control has no approved version effective today to evaluate.");
                if (version.OwnerMemberId != actor.MemberId && !await authority.ManagesProgramAsync(request.TenantId, actor,
                        request.ProgramId, token).ConfigureAwait(false))
                    return PrepareFailure(RequestErrorKind.Forbidden,
                        "Only the control owner or a program manager may evaluate this control.");
                var plan = await ControlEvaluationPlanReader.ReadAsync(reader, events, content, request.TenantId,
                    request.ProgramId, request.ControlId, token).ConfigureAwait(false);
                var planned = plan.FirstOrDefault(version => version.PlanVersionId == request.PlanVersionId);
                if (planned is null)
                    return PrepareFailure(RequestErrorKind.NotFound, "The control evaluation plan version was not found.");
                if (planned.ControlVersionId != version.VersionId)
                    return PrepareFailure(RequestErrorKind.Conflict, "The evaluation plan is bound to a different control version.");
                if (request.RetestOfEvaluationId is null && planned.Version != plan.Count)
                    return PrepareFailure(RequestErrorKind.Conflict,
                        "A new evaluation must use the current control evaluation plan version.");
                if (planned.TesterIndependenceRequired && (version.OwnerMemberId == actor.MemberId ||
                        version.OwnerPersonId is { } ownerPersonId && (await reader.HydrateAsync(
                            new Person(request.TenantId, ownerPersonId), token).ConfigureAwait(false))
                        .LinkedMemberIds.Contains(actor.MemberId)))
                    return PrepareFailure(RequestErrorKind.Forbidden,
                        "This evaluation plan requires an evaluator independent of the control owner.");
                if (planned.Version < 1)
                    return PrepareFailure(RequestErrorKind.Validation,
                        "An evaluation must use an exact control-evaluation plan version.");

                IReadOnlyList<Uuid> retested = [];
                if (request.RetestOfEvaluationId is { } predecessorId)
                {
                    var (predecessorOwner, predecessor) = await evaluations.ReadAsync(request.TenantId, predecessorId,
                        default, token).ConfigureAwait(false);
                    var failure = predecessor is null || !predecessorOwner.Belongs(request.ProgramId, request.ControlId)
                        ? CommandFailure.MissingRecord("The evaluation to retest was not found.")
                        : ControlEvaluationRules.CheckRetest(predecessor, request.ControlId, planned.Version);
                    if (failure is not null)
                        return Result<FirstResponseDescriptor>.Failure(failure.ToRequestError());
                    var (earlier, next) = await evaluations.ReadRetestsAsync(predecessor!, token).ConfigureAwait(false);
                    if (ControlEvaluationRules.CheckRetestIdentity(earlier, next, request.EvaluationId) is { } competing)
                        return Result<FirstResponseDescriptor>.Failure(competing.ToRequestError());
                    var accepted = predecessor!.AcceptedSubmission!;
                    retested = accepted.Deviations.Where(static deviation =>
                        deviation.Classification == ControlEvaluationStates.Material)
                        .Select(static deviation => deviation.DeviationId).ToArray();
                    predecessorProof = new NativeFactReference(predecessorOwner.Stream, predecessor.AcceptingFact!.Value.EventId,
                        predecessor.AcceptingFact.Value.AggregateVersion);
                }

                var procedure = ControlEvaluationRules.Clean(planned.Steps);
                if (ControlEvaluationRules.ValidateProcedure(procedure) is { } invalid)
                    return Result<FirstResponseDescriptor>.Failure(invalid.ToRequestError());
                steps = await NativeContent.WriteAsync(content, request.TenantId, ControlEvaluationContent.StepsSchema,
                    procedure, token).ConfigureAwait(false);
                retestIds = await NativeContent.WriteAsync(content, request.TenantId,
                    ControlEvaluationContent.RetestDeviationsSchema, retested, token).ConfigureAwait(false);
                (controlVersionId, planVersionId, planVersion) = (version.VersionId, planned.PlanVersionId, planned.Version);
                var started = new ControlEvaluationState(request.TenantId, request.ProgramId, request.ControlId,
                    request.EvaluationId, controlVersionId, planVersionId, planVersion, procedure, actor.MemberId, member,
                    now, request.RetestOfEvaluationId, retested, predecessorProof, 1);
                (response, result) = await NativeContent.FreezeAsync(content, request.TenantId,
                    ControlEvaluationContent.ViewSchema, started.ToView([]), token).ConfigureAwait(false);
                preparedCut = EvaluationPreparedCut.Capture(owner);
                return Result<FirstResponseDescriptor>.Success(response!);
            },
            (ControlEvaluation owner, ImmutableContentRef frozen) =>
            {
                if (preparedCut?.Matches(owner) != true)
                    return EvaluationPreparedCut.Changed();
                return owner.Start(provenance, request.ProgramId,
                    request.ControlId, controlVersionId, planVersionId, planVersion, steps!, actor.MemberId, member, now,
                    request.RetestOfEvaluationId, predecessorProof, retestIds!, frozen, result!);
            }), context, ct).ConfigureAwait(false);
        return await NativeContent.ResponseAsync<ControlEvaluationView>(content, request.TenantId, outcome, ct)
            .ConfigureAwait(false);
    }

    static Result<FirstResponseDescriptor> PrepareFailure(RequestErrorKind kind, string message) =>
        Result<FirstResponseDescriptor>.Failure(new RequestError(kind, message));

    static Result<ControlEvaluationView> Failure(RequestErrorKind kind, string message) =>
        Result<ControlEvaluationView>.Failure(new RequestError(kind, message));
}
