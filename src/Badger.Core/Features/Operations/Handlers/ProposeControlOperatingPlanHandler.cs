using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Controls.Readers;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Operations.Handlers;

/// <summary>
///     Proposes a plan for the control's exact current approved version after verifying every holder against source
///     records and checking reviewer independence. The immutable plan version id is the logical operation identity,
///     so an exact retry returns the original frozen view even after later changes to the line. A proposal may replace the
///     plan that is still pending, for example after the control version it targets was succeeded.
/// </summary>
public sealed class ProposeControlOperatingPlanHandler(NativeOperationExecutor operations,
    ControlOperationsReader operatingReader, IAggregateReader reader, ControlReader controlSources, OperatingAuthority authority,
    IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<ProposeControlOperatingPlan, ControlOperatingPlanView>
{
    const string CommandKind = "ProposeControlOperatingPlan";

    public ValueTask<Result<ControlOperatingPlanView>> HandleAsync(
        IRequestContext<ProposeControlOperatingPlan> context, CancellationToken ct) =>
        ControlSourceFailures.ClassifyAsync(() => HandleCoreAsync(context, ct));

    async ValueTask<Result<ControlOperatingPlanView>> HandleCoreAsync(
        IRequestContext<ProposeControlOperatingPlan> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.PlanVersionId == Uuid.Empty || request.ExpectedRevision < 0)
            return Result<ControlOperatingPlanView>.Failure(new RequestError(RequestErrorKind.Validation,
                "A plan proposal requires a plan version id and a non-negative expected revision."));
        var actor = OperationsActor.From(context.Actor, request.TenantId);
        var now = clock.GetUtcNow();
        var stream = new ControlOperatingPlan(request.TenantId, request.ProgramId, request.ControlId).Stream;
        var provenance = ControlOperationsSource.Provenance(request.PlanVersionId, CommandKind, stream, actor,
            request.ExpectedRevision, AuthoredIntentDigest.Compute(request), now);
        var binding = AcceptedOperationBinding.Of(provenance);

        FirstResponseDescriptor? response = null;
        ImmutableContentRef? planContent = null;
        ImmutableContentRef? result = null;

        var outcome = await operations.ExecuteAsync(new NativeOperation<ControlOperatingPlan>(binding,
            () => new ControlOperatingPlan(request.TenantId, request.ProgramId, request.ControlId,
                request.PlanVersionId), plan => plan.Acceptance,
            async (current, token) =>
            {
                try
                {
                    var line = await operatingReader.ComposeLineAsync(current, token).ConfigureAwait(false);
                    var checkedPlan = await OperatingPlanChecks.CheckAsync(controlSources, authority, request.TenantId,
                        request.ProgramId, request.ControlId, request.ControlVersionId, request.Owner, request.BackupOwner,
                        request.ReviewerMemberId, token).ConfigureAwait(false);
                    if (!checkedPlan.IsSuccess)
                        return Result<FirstResponseDescriptor>.Failure(checkedPlan.Error!);
                    var (version, reviewerHoldsWork) = checkedPlan.Value;
                    SeparationOfDutiesWaiver? waiver = null;
                    if (request.SeparationOfDutiesWaiverId is { } waiverId)
                        waiver = await reader.HydrateAsync(new SeparationOfDutiesWaiver(request.TenantId, waiverId), token)
                            .ConfigureAwait(false);
                    var failure = ControlOperationRules.CheckProposal(line, request.TenantId, request.ExpectedRevision,
                        version, request.Owner, request.BackupOwner, request.ReviewerMemberId, reviewerHoldsWork,
                        request.Cadence, request.EffectiveFrom, request.Rationale, now, waiver,
                        request.ReplacesPlanVersionId);
                    if (failure is not null)
                        return Result<FirstResponseDescriptor>.Failure(failure.ToRequestError());
                    var clean = ControlCadenceSchedule.Clean(request.Cadence);
                    var view = new ControlOperatingPlanView(request.TenantId, request.ProgramId, request.ControlId,
                        request.PlanVersionId, request.ExpectedRevision + 1, ControlOperationStates.PendingApproval,
                        version.VersionId, request.Owner, request.BackupOwner, request.ReviewerMemberId, clean,
                        ControlCadenceSchedule.Describe(clean), version.Content.ExpectedEvidenceDescriptions.ToArray(),
                        request.EffectiveFrom, null, request.Rationale.Trim(), actor.MemberId,
                        ActorReference.ForMember(actor.MemberId, actor.Display), now, waiver?.Id);
                    planContent = await ControlOperatingContent.WriteAsync(content, request.TenantId,
                        ControlOperatingContent.PlanSchema, view, token).ConfigureAwait(false);
                    result = await ControlOperatingContent.WriteResultAsync(content, request.TenantId,
                        ControlOperatingContent.PlanSchema, planContent, token).ConfigureAwait(false);
                    response = ControlOperatingContent.OkResponse(ControlOperatingContent.PlanSchema, planContent);
                    return Result<FirstResponseDescriptor>.Success(response!);
                }
                catch (ImmutableContentIntegrityException failure)
                {
                    return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "The exact operating source content cannot be verified.", failure is ImmutableContentUnavailableException));
                }
            },
            (ControlOperatingPlan plan, ImmutableContentRef frozen) =>
                plan.Propose(provenance, planContent!, frozen, result!, request.ReplacesPlanVersionId)), context, ct).ConfigureAwait(false);
        return await ControlOperatingContent.ResponseAsync<ControlOperatingPlanView>(content, request.TenantId,
            outcome, ct).ConfigureAwait(false);
    }

}
