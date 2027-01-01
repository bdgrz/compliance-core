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
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Readiness.Services;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Commands;
using Badger.Features.Readiness.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Readiness.Handlers;

/// <summary>
///     Records the plan of one gap on its own owner. <c>ExpectedRevision</c> is the revision of the gap plan. The frozen
///     first response is the plan view, so an exact retry returns the original plan after later plans; a gap plan held
///     by a readiness decision refuses the change until the decision settles.
/// </summary>
public sealed class PlanReadinessGapHandler(NativeOperationExecutor operations,
    ReadinessReader readiness, IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<PlanReadinessGap, ReadinessGapPlanView>
{
    public ValueTask<Result<ReadinessGapPlanView>> HandleAsync(IRequestContext<PlanReadinessGap> context,
        CancellationToken ct) =>
        ReadinessContent.ClassifyAsync(() => HandleCoreAsync(context, ct));

    async ValueTask<Result<ReadinessGapPlanView>> HandleCoreAsync(IRequestContext<PlanReadinessGap> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.GapId == Uuid.Empty || request.ExpectedRevision < 0)
            return Failure(RequestErrorKind.Validation,
                "A gap plan requires a command id, a gap and a non-negative expected revision.");
        var actor = ReadinessActor.From(context, request.TenantId);
        var actorReference = ActorReference.ForMember(actor.MemberId, actor.Display);
        var now = clock.GetUtcNow();
        var stream = new ReadinessGapPlan(request.TenantId, request.ProgramId, request.GapId).Stream;
        var provenance = ReadinessContent.Provenance(request.CommandId, "PlanReadinessGap", stream,
            actorReference, (ulong)request.ExpectedRevision, ReadinessCommands.Digest(request), now);
        var binding = AcceptedOperationBinding.Of(provenance);

        ImmutableContentRef? planContent = null;
        ImmutableContentRef? result = null;

        var outcome = await operations.ExecuteAsync(new NativeOperation<ReadinessGapPlan>(binding,
            () => new ReadinessGapPlan(request.TenantId, request.ProgramId, request.GapId, request.CommandId),
            plan => plan.Acceptance,
            PrepareAsync,
            (ReadinessGapPlan plan, ImmutableContentRef frozen) => plan.Plan(provenance, planContent!, frozen, result!)),
            context, ct).ConfigureAwait(false);
        return await ReadinessContent.ResponseAsync<ReadinessGapPlanView>(content, request.TenantId, outcome, ct)
            .ConfigureAwait(false);

        async ValueTask<Result<FirstResponseDescriptor>> PrepareAsync(ReadinessGapPlan plan, CancellationToken token)
        {
            try
            {
                var program = await readiness.ReadProgramAsync(request.TenantId, request.ProgramId, token)
                    .ConfigureAwait(false);
                if (!await readiness.HasGapAsync(request.TenantId, program, request.GapId, token).ConfigureAwait(false))
                    return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.NotFound, "The readiness gap was not found."));
            }
            catch (ImmutableContentIntegrityException exception)
            {
                return Result<FirstResponseDescriptor>.Failure(GetReadinessAssessmentHandler.Unverified(exception));
            }

            var prepared = plan.PreparePlan(request.ExpectedRevision);
            if (!prepared.IsSuccess)
                return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
            if (request.OwnerMemberId == Uuid.Empty || request.TargetDate == default ||
                !ReadinessDecisionRules.IsBoundedText(request.Action))
                return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Validation,
                    "A gap plan requires an owner, a target date, and an action of at most 4000 characters."));
            if (request.TargetDate < DateOnly.FromDateTime(now.UtcDateTime))
                return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Validation, "A gap plan target date cannot be in the past."));
            var view = new ReadinessGapPlanView(request.GapId, request.OwnerMemberId, request.TargetDate,
                request.Action.Trim(), actorReference, now)
            { Revision = plan.Revision + 1 };
            planContent = await ReadinessContent.WriteAsync(content, request.TenantId, ReadinessContent.PlanSchema, view,
                token).ConfigureAwait(false);
            var frozen = await ReadinessContent.FreezeAsync(content, request.TenantId,
                ReadinessContent.PlanViewSchema, view, token).ConfigureAwait(false);
            result = frozen.Result;
            return Result<FirstResponseDescriptor>.Success(frozen.Response);
        }
    }

    static Result<ReadinessGapPlanView> Failure(RequestErrorKind kind, string message) =>
        Result<ReadinessGapPlanView>.Failure(new RequestError(kind, message));
}
