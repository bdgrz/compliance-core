using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Controls.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Controls.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Queries;
using Badger.Features.Operations.Readers;
using Badger.Features.Work.Commands;
namespace Badger.Features.Operations.Handlers;

/// <summary>Shows what a proposed plan would schedule, conflict with, and reassign; records nothing.</summary>
public sealed class PreviewControlOperatingPlanHandler(ControlReader controlSources,
    ControlOperationsReader operations, OperatingAuthority authority)
    : IRequestHandler<PreviewControlOperatingPlan, ControlOperatingPlanPreview>
{
    const int UpcomingCount = 4;

    public ValueTask<Result<ControlOperatingPlanPreview>> HandleAsync(
        IRequestContext<PreviewControlOperatingPlan> context, CancellationToken ct) =>
        ControlSourceFailures.ClassifyAsync(() => HandleCoreAsync(context, ct));

    async ValueTask<Result<ControlOperatingPlanPreview>> HandleCoreAsync(
        IRequestContext<PreviewControlOperatingPlan> context, CancellationToken ct)
    {
        var request = context.Request;
        var checkedPlan = await OperatingPlanChecks.CheckAsync(controlSources, authority, request.TenantId,
            request.ProgramId, request.ControlId, request.ControlVersionId, request.Owner,
            request.BackupOwner, request.ReviewerMemberId, ct).ConfigureAwait(false);
        if (!checkedPlan.IsSuccess)
            return Result<ControlOperatingPlanPreview>.Failure(checkedPlan.Error!);
        var (version, reviewerHoldsWork) = checkedPlan.Value;
        var ledger = await operations.ReadControlAsync(request.TenantId, request.ProgramId, request.ControlId, ct)
            .ConfigureAwait(false);
        if (ControlOperationRules.ValidatePlan(version, request.Owner, request.BackupOwner,
                request.ReviewerMemberId, request.Cadence, request.EffectiveFrom,
                ledger.CurrentPlan(request.ControlId)) is { } invalid)
            return Result<ControlOperatingPlanPreview>.Failure(new RequestError(
                RequestErrorKind.Validation, invalid.Message!));
        var upcoming = ControlCadenceSchedule.Periods(request.Cadence, request.EffectiveFrom,
                version.EffectiveUntil, request.EffectiveFrom.AddYears(2))
            .Take(UpcomingCount)
            .Select(period => new ControlOccurrenceView(request.TenantId, request.ProgramId,
                request.ControlId, ControlOccurrenceIdentity.Of(request.TenantId,
                    request.ProgramId, request.ControlId, ControlOccurrenceIdentity.WindowOf(period)), 0, ControlOperationStates.Expected,
                ControlOperationStates.Expected, version.VersionId, Uuid.Empty, period.Start,
                period.End, period.DueOn, null, request.Owner, [], [], []))
            .ToArray();
        string[] conflicts = reviewerHoldsWork
            ? ["self_review: the reviewer also holds the control's operating work and needs an approved SoD waiver."]
            : [];
        return Result<ControlOperatingPlanPreview>.Success(new ControlOperatingPlanPreview(
            ControlCadenceSchedule.Describe(request.Cadence),
            version.Content.ExpectedEvidenceDescriptions, upcoming, conflicts,
            ledger.OpenWorkToReassign(request.ControlId, request.Owner, Uuid.Empty)));
    }
}
