using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AdvisorCollaboration.Commands;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.AdvisorCollaboration.Queries;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Queries;
using Badger.Features.Criteria.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Queries;
using Badger.Features.Readiness.Queries;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Commands;
namespace Badger.Features.Programs.Authorizers;

sealed class ProgramManagementAuthorizer(ITenantMembershipDirectoryReader memberships,
    ITenantActivity tenants,
    IAccessGrantPermissionAuthorizer scopedPermissions,
    IProgramResourceScopeResolver resourceScopes,
    ProfessionalAdvisoryReadAccess? professionalAdvisoryRead = null,
    IAccessGrantRolePermissionAuthorizer? rolePermissions = null)
    : IRequestAuthorizer<IProgramManagementRequest>
{
    public async ValueTask<Result> AuthorizeAsync(IRequestContext<IProgramManagementRequest> context,
        CancellationToken ct)
    {
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "Program administration requires a Bdgrz user identity."));
        var tenantId = context.Request.TenantId;
        if (context.Request is ListAdvisorRequests handoffs && professionalAdvisoryRead is not null &&
            await professionalAdvisoryRead.GetListVisibilityAsync(tenantId,
                handoffs.ProgramId, userId, ct).ConfigureAwait(false) ==
            AdvisorHandoffListVisibility.SharedOnly)
            return Result.Success;
        if (context.Request is GetAdvisorSharedSource sharedSource &&
            professionalAdvisoryRead is not null &&
            await professionalAdvisoryRead.CanReadSelectedSourceAsync(tenantId,
                sharedSource.ProgramId, sharedSource.HandoffId, sharedSource.SourceFamily,
                sharedSource.RecordId, sharedSource.EntryId, userId, ct).ConfigureAwait(false))
            return Result.Success;
        if (context.Request is GetAdvisorRequest handoff && professionalAdvisoryRead is not null &&
            await professionalAdvisoryRead.CanReadHandoffAsync(tenantId, handoff.ProgramId,
                handoff.AdvisorRequestId, userId, ct).ConfigureAwait(false))
            return Result.Success;
        if (context.Request is ListAdvisorFeedback feedback && professionalAdvisoryRead is not null &&
            await professionalAdvisoryRead.CanReadHandoffAsync(tenantId, feedback.ProgramId,
                feedback.HandoffId, userId, ct).ConfigureAwait(false))
            return Result.Success;
        if (context.Request is CorrectAdvisorFeedback correction && professionalAdvisoryRead is not null &&
            await professionalAdvisoryRead.CanCorrectFeedbackAsync(tenantId, correction.ProgramId,
                correction.HandoffId, correction.FeedbackId, userId, ct).ConfigureAwait(false))
            return Result.Success;
        if (context.Request is RecordAdvisorFeedback advisorFeedback)
            return professionalAdvisoryRead is not null &&
                   await professionalAdvisoryRead.CanRecordFeedbackAsync(tenantId,
                       advisorFeedback.ProgramId, advisorFeedback.HandoffId,
                       advisorFeedback.SelectedSource ?? new AdvisorRecordVersion(
                           advisorFeedback.RecordId, advisorFeedback.RecordVersionId), userId, ct)
                       .ConfigureAwait(false)
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The shared advisor handoff was not found."));
        if (context.Request is ListReadinessAnnotations annotations && professionalAdvisoryRead is not null &&
            await professionalAdvisoryRead.CanReadAsync(tenantId, annotations.ProgramId, userId, ct)
                .ConfigureAwait(false))
            return Result.Success;

        var membership = await memberships.GetAsync(tenantId.ToString(), userId, ct).ConfigureAwait(false);
        if (membership is null || membership.IsSuspended || membership.IsDeprovisioned)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound, "The tenant was not found."));
        if (membership.Affiliation == "firm_staff")
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Firm staff require an accepted engagement to access client work."));
        if (membership.Affiliation == "guest")
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Guest members may access only records exposed by an active advisor handoff."));
        if (!await tenants.IsActiveAsync(tenantId, ct).ConfigureAwait(false))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden, "The tenant is not active."));
        var memberId = RbacIds.Member(tenantId, userId);

        if (context.Request is IProgramScopedRequest scoped)
        {
            if (!await resourceScopes.IsTenantProgramAsync(tenantId, scoped.ProgramId, ct)
                    .ConfigureAwait(false))
                return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The program was not found."));
            if (RequiresComplianceLead(context.Request))
            {
                var complianceLead = rolePermissions is not null &&
                    await rolePermissions.IsAllowedAsRoleAsync(tenantId, userId, memberId,
                        scoped.ProgramId, BuiltInRbac.ComplianceManagementRoleId(tenantId),
                        scoped.RequiredPermission, ct).ConfigureAwait(false);
                return complianceLead
                    ? Result.Success
                    : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                        "This operation requires a current Compliance Lead grant."));
            }
            var scopedAllowed = await scopedPermissions.IsAllowedAsync(tenantId, userId, memberId,
                    scoped.ProgramId, scoped.RequiredPermission, ct)
                .ConfigureAwait(false);
            return scopedAllowed
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                    "The actor may not manage this program."));
        }

        if (context.Request is PreviewApplicationChange preview)
        {
            // The preview summarizes references across an application and may cross Programs.
            // A grant to one Program cannot authorize the whole tenant-owned response.
            if (!await resourceScopes.IsTenantApplicationAsync(tenantId, preview.ApplicationId, ct)
                    .ConfigureAwait(false))
                return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The application was not found."));
            var visibility = await scopedPermissions.GetProgramVisibilityAsync(tenantId, userId,
                    memberId, IProgramReadRequest.ReadPermission, ct)
                .ConfigureAwait(false);
            return visibility.OrganizationWide
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                    "Application impact preview requires organization-wide program access."));
        }

        if (context.Request is DecideAccessReviewScope decision)
        {
            // M0-D05: the Compliance Lead approves scope. Until a dedicated role exists this is an
            // organization-wide program-management grant, not a grant to one Program.
            if (!await resourceScopes.IsTenantApplicationAsync(tenantId, decision.ApplicationId, ct)
                    .ConfigureAwait(false))
                return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The application was not found."));
            var visibility = await scopedPermissions.GetProgramVisibilityAsync(tenantId, userId,
                    memberId, IProgramScopedRequest.ManagementPermission, ct)
                .ConfigureAwait(false);
            return visibility.OrganizationWide
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                    "Access-review scope approval requires organization-wide program management."));
        }

        if (context.Request is ListPrograms or ListClientServices)
        {
            var visibility = await scopedPermissions.GetProgramVisibilityAsync(tenantId, userId,
                    memberId, IProgramReadRequest.ReadPermission, ct)
                .ConfigureAwait(false);
            return visibility.HasAnyAccess
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                    "The actor may not access any program in this organization."));
        }

        if (context.Request is IProgramResourceRequest resource)
        {
            var programId = await resourceScopes.ResolveProgramIdAsync(tenantId, resource, ct)
                .ConfigureAwait(false);
            if (programId is null)
                return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The program-owned resource was not found."));
            var allowed = await scopedPermissions.IsAllowedAsync(tenantId, userId, memberId,
                    programId.Value, resource.RequiredPermission, ct)
                .ConfigureAwait(false);
            return allowed
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                    "The actor may not access this program-owned resource."));
        }

        // Program creation is organization-scoped; a grant to one existing program cannot
        // authorize creating another. Existing program records must carry or resolve that scope.
        if (context.Request is CreateProgram or CreateProgramV3 or SetCriteriaTextOverlay)
        {
            var organizationAccess = await scopedPermissions.GetProgramVisibilityAsync(tenantId,
                    userId, memberId, IProgramScopedRequest.ManagementPermission, ct)
                .ConfigureAwait(false);
            return organizationAccess.OrganizationWide
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                    "This operation requires organization-wide program management."));
        }

        return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
            "The request does not identify an authorized program scope."));
    }

    static bool RequiresComplianceLead(IProgramManagementRequest request) => request is
        IProgramLeadMutationRequest or CreateAdvisorHandoff or ReviseAdvisorHandoffSelection or MarkAdvisorHandoffReadyForReview or
        PreviewAdvisorHandoff or Badger.Features.Evidence.Commands.WithdrawEvidenceSupport;
}
