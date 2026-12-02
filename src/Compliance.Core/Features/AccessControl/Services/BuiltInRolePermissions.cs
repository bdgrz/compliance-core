using Cntryl.Portia;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.AccessControl.Commands;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
namespace Bdgrz.Compliance.Features.AccessControl.Services;

static class BuiltInRolePermissions
{
    public static IEnumerable<AssignRolePermission> Create(Uuid tenantId)
    {
        var administrator = BuiltInRbac.TenantAdministrationRoleId(tenantId);
        var lead = BuiltInRbac.ComplianceManagementRoleId(tenantId);
        var contributor = BuiltInRbac.ComplianceParticipationRoleId(tenantId);
        var viewer = BuiltInRbac.ViewerRoleId(tenantId);
        foreach (var role in new[] { administrator, lead, contributor, viewer })
            yield return RbacPermissionEffects.Assign(tenantId, role, RbacPermissions.TenantAccess);
        yield return RbacPermissionEffects.Assign(tenantId, administrator, RbacPermissions.TenantRbacManage);
        string[] managerPermissions =
        [
            RbacPermissions.ProgramManage,
            "policies.approve",
            RbacPermissions.ApplicationInventoryManage,
            RbacPermissions.ApplicationRestrictedRead,
            RbacPermissions.ComplianceRecordRestrictedRead,
            RbacPermissions.ComplianceRecordRestrictedWrite,
            RbacPermissions.TechnologyInventoryManage,
            RbacPermissions.TechnologyInventoryRestrictedRead,
            RbacPermissions.ProviderInventoryManage,
            RbacPermissions.WorkforceManage,
            RbacPermissions.AccessReviewManage,
            FieldClasses.WorkforcePersonalDetails.ReadPermission,
        ];
        foreach (var role in new[] { administrator, lead })
            foreach (var permission in managerPermissions)
                yield return RbacPermissionEffects.Assign(tenantId, role, permission);
        foreach (var role in new[] { administrator, lead, contributor })
        {
            yield return RbacPermissionEffects.Assign(tenantId, role, RbacPermissions.ApplicationImportStage);
            yield return RbacPermissionEffects.Assign(tenantId, role, RbacPermissions.EvidenceRedactionPrepare);
        }
        yield return RbacPermissionEffects.Assign(tenantId, administrator, FieldClasses.WorkforceManagerChain.ReadPermission);
        yield return RbacPermissionEffects.Assign(tenantId, lead, FieldClasses.WorkforceManagerChain.ReadPermission);
        yield return RbacPermissionEffects.Assign(tenantId, lead, RbacPermissions.EvidenceRedactionApprove);
        foreach (var role in new[] { lead, contributor })
            yield return RbacPermissionEffects.Assign(tenantId, role,
                Bdgrz.Compliance.Features.Remediation.Contracts.WaiverPermissions.Request);
        foreach (var role in new[] { administrator, lead })
            yield return RbacPermissionEffects.Assign(tenantId, role,
                Bdgrz.Compliance.Features.Remediation.Contracts.WaiverPermissions.Review);
        yield return RbacPermissionEffects.Assign(tenantId, lead,
            Bdgrz.Compliance.Features.Remediation.Contracts.CorrectiveActionPermissions.Cancel);
        yield return RbacPermissionEffects.Assign(tenantId, lead,
            Bdgrz.Compliance.Features.Remediation.Contracts.CorrectiveActionPermissions.Change);
        foreach (var role in new[] { lead, contributor })
            yield return RbacPermissionEffects.Assign(tenantId, role,
                Bdgrz.Compliance.Features.Remediation.Contracts.FindingAnalysisPermissions.Revise);
        yield return RbacPermissionEffects.Assign(tenantId, lead,
            Bdgrz.Compliance.Features.Remediation.Contracts.FindingClosurePermissions.Propose);
        yield return RbacPermissionEffects.Assign(tenantId, lead,
            Bdgrz.Compliance.Features.Remediation.Contracts.FindingClosurePermissions.Review);
        yield return RbacPermissionEffects.Assign(tenantId, lead,
            Bdgrz.Compliance.Features.Remediation.Contracts.FindingClosurePermissions.Reopen);
        foreach (var role in new[] { lead, contributor })
            yield return RbacPermissionEffects.Assign(tenantId, role,
                Bdgrz.Compliance.Features.Workforce.Services.ServiceIdentityPermissions.Record);
        yield return RbacPermissionEffects.Assign(tenantId, lead,
            Bdgrz.Compliance.Features.Workforce.Services.ServiceIdentityPermissions.Manage);
        yield return RbacPermissionEffects.Assign(tenantId, lead,
            Bdgrz.Compliance.Features.Workforce.Services.ServiceIdentityPermissions.Review);
        yield return RbacPermissionEffects.Assign(tenantId, lead,
            Bdgrz.Compliance.Features.Evidence.Services.EvidenceSupportPermissions.Withdraw);
        yield return RbacPermissionEffects.Assign(tenantId, viewer, RbacPermissions.EvidenceArtifactRead);
    }
}
