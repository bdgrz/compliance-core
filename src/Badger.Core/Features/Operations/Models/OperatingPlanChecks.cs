using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Operations.Services;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Operations.Models;

/// <summary>Source-record checks shared by plan proposal and preview.</summary>
static class OperatingPlanChecks
{
    public static async ValueTask<Result<(ControlVersionView Version, bool ReviewerHoldsWork)>>
        CheckAsync(ControlReader controlSources, OperatingAuthority authority, Uuid tenantId,
            Uuid programId, Uuid controlId, Uuid controlVersionId, OperatingHolder owner,
            OperatingHolder? backupOwner, Uuid reviewerMemberId, CancellationToken ct)
    {
        var control = await ControlOperationsSource.LoadControlAsync(controlSources, tenantId, programId,
            controlId, ct).ConfigureAwait(false);
        if (control is null)
            return Failure(ControlOperationsSource.ControlNotFound());
        if (control.IsRetired || control.ApprovedVersion is not { Status: "approved" } version)
            return Failure(new RequestError(RequestErrorKind.Conflict,
                "Only an active control with an approved version can receive an operating plan."));
        if (version.VersionId != controlVersionId)
            return Failure(new RequestError(RequestErrorKind.Conflict,
                "An operating plan must target the control's exact current approved version."));
        foreach (var holder in new[] { owner, backupOwner,
                     new OperatingHolder(OperatingAuthority.MemberHolder, reviewerMemberId) })
            if (holder is not null && holder.Id != Uuid.Empty &&
                !await authority.IsActiveAsync(tenantId, holder, ct).ConfigureAwait(false))
                return Failure(new RequestError(RequestErrorKind.Validation,
                    "Every operating holder must be an active member, an existing workforce person, or an active team."));
        var reviewerHoldsWork =
            await authority.HoldsAsync(tenantId, owner, reviewerMemberId, ct).ConfigureAwait(false) ||
            await authority.HoldsAsync(tenantId, backupOwner, reviewerMemberId, ct)
                .ConfigureAwait(false);
        return Result<(ControlVersionView, bool)>.Success((version, reviewerHoldsWork));
    }

    static Result<(ControlVersionView, bool)> Failure(RequestError error) =>
        Result<(ControlVersionView, bool)>.Failure(error);
}
