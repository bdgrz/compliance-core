using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Controls.Readers;
using Badger.Features.Evidence.Models;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Work.Commands;
namespace Badger.Features.Operations.Handlers;

/// <summary>
///     Records the acting member's own plan approval; HTTP-only. Approval re-verifies that the plan still targets the
///     control's current approved version and freezes the complete list of open work that moves to the approved
///     owner. An exact retry returns the original frozen view.
/// </summary>
public sealed class ApproveControlOperatingPlanHandler(NativeOperationExecutor operations,
    ControlOperationsReader operatingReader, IAggregateReader reader, ControlReader controlSources, IImmutableContentStore content,
    TimeProvider clock) : IRequestHandler<ApproveControlOperatingPlan, ControlOperatingPlanView>
{
    const string CommandKind = "ApproveControlOperatingPlan";

    public ValueTask<Result<ControlOperatingPlanView>> HandleAsync(
        IRequestContext<ApproveControlOperatingPlan> context, CancellationToken ct) =>
        ControlSourceFailures.ClassifyAsync(() => HandleCoreAsync(context, ct));

    async ValueTask<Result<ControlOperatingPlanView>> HandleCoreAsync(
        IRequestContext<ApproveControlOperatingPlan> context, CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return Result<ControlOperatingPlanView>.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Operating plan approval requires personal HTTP submission."));
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.PlanVersionId == Uuid.Empty || request.ExpectedRevision < 0)
            return Result<ControlOperatingPlanView>.Failure(new RequestError(RequestErrorKind.Validation,
                "A plan approval requires a command id, a plan version and a non-negative expected revision."));
        var actor = OperationsActor.From(context.Actor, request.TenantId);
        var now = clock.GetUtcNow();
        var stream = new ControlOperatingPlan(request.TenantId, request.ProgramId, request.ControlId).Stream;
        var provenance = ControlOperationsSource.Provenance(request.CommandId, CommandKind, stream, actor,
            request.ExpectedRevision, AuthoredIntentDigest.Compute(request), now);
        var binding = AcceptedOperationBinding.Of(provenance);

        FirstResponseDescriptor? response = null;
        ImmutableContentRef? reassignments = null;
        ImmutableContentRef? result = null;

        var outcome = await operations.ExecuteAsync(new NativeOperation<ControlOperatingPlan>(binding,
            () => new ControlOperatingPlan(request.TenantId, request.ProgramId, request.ControlId,
                request.CommandId), plan => plan.Acceptance,
            async (current, token) =>
            {
                try
                {
                    var line = await operatingReader.ComposeLineAsync(current, token).ConfigureAwait(false);
                    var control = await ControlOperationsSource.LoadControlAsync(controlSources, request.TenantId, request.ProgramId,
                        request.ControlId, token).ConfigureAwait(false);
                    if (control is null)
                        return Result<FirstResponseDescriptor>.Failure(ControlOperationsSource.ControlNotFound());
                    SeparationOfDutiesWaiver? waiver = null;
                    if (request.SeparationOfDutiesWaiverId is { } waiverId)
                        waiver = await reader.HydrateAsync(new SeparationOfDutiesWaiver(request.TenantId, waiverId), token)
                            .ConfigureAwait(false);
                    var plan = line.Find(request.PlanVersionId);
                    var failure = plan is not null && plan.Status == ControlOperationStates.PendingApproval &&
                                  (control.IsRetired || control.ApprovedVersion?.VersionId != plan.ControlVersionId ||
                                   control.ApprovedVersion.Status != ControlOperationStates.Approved)
                        ? CommandFailure.StateConflict("The plan no longer targets the control's current approved version.")
                        : ControlOperationRules.CheckApproval(line, request.TenantId, request.ExpectedRevision,
                            request.PlanVersionId, request.Rationale, actor.MemberId, now, waiver);
                    if (failure is not null)
                        return Result<FirstResponseDescriptor>.Failure(failure.ToRequestError());
                    var snapshot = await operatingReader.ReadControlAsync(request.TenantId, request.ProgramId,
                        request.ControlId, token).ConfigureAwait(false);
                    var moves = snapshot.OpenWorkToReassign(request.ControlId, plan!.Owner, request.PlanVersionId);
                    var approved = plan with
                    {
                        Status = ControlOperationStates.Approved,
                        Revision = request.ExpectedRevision + 1,
                        ApprovedBy = ActorReference.ForMember(actor.MemberId, actor.Display),
                        ApprovedAt = now,
                        ApprovalRationale = request.Rationale.Trim(),
                        ApprovalSeparationOfDutiesWaiverId = waiver?.Id,
                        Reassignments = moves,
                    };
                    reassignments = await ControlOperatingContent.WriteAsync(content, request.TenantId,
                        ControlOperatingContent.ReassignmentsSchema, moves, token).ConfigureAwait(false);
                    var body = await ControlOperatingContent.WriteAsync(content, request.TenantId,
                        ControlOperatingContent.ApprovedPlanSchema, approved, token).ConfigureAwait(false);
                    result = await ControlOperatingContent.WriteResultAsync(content, request.TenantId,
                        ControlOperatingContent.ApprovedPlanSchema, body, token).ConfigureAwait(false);
                    response = ControlOperatingContent.OkResponse(ControlOperatingContent.ApprovedPlanSchema, body);
                    return Result<FirstResponseDescriptor>.Success(response!);
                }
                catch (ImmutableContentIntegrityException failure)
                {
                    return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "The exact operating source content cannot be verified.", failure is ImmutableContentUnavailableException));
                }
            },
            (ControlOperatingPlan plan, ImmutableContentRef frozen) => plan.Approve(provenance,
                request.PlanVersionId, actor.MemberId, ActorReference.ForMember(actor.MemberId, actor.Display), now,
                request.Rationale.Trim(), request.SeparationOfDutiesWaiverId, reassignments!, frozen, result!)),
            context, ct).ConfigureAwait(false);
        return await ControlOperatingContent.ResponseAsync<ControlOperatingPlanView>(content, request.TenantId,
            outcome, ct).ConfigureAwait(false);
    }

}
