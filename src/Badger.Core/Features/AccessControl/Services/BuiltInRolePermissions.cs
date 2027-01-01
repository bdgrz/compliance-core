using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.AccessControl.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Services;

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
                Badger.Features.Remediation.Contracts.WaiverPermissions.Request);
        foreach (var role in new[] { administrator, lead })
            yield return RbacPermissionEffects.Assign(tenantId, role,
                Badger.Features.Remediation.Contracts.WaiverPermissions.Review);
        yield return RbacPermissionEffects.Assign(tenantId, lead,
            Badger.Features.Remediation.Contracts.CorrectiveActionPermissions.Cancel);
        yield return RbacPermissionEffects.Assign(tenantId, lead,
            Badger.Features.Remediation.Contracts.CorrectiveActionPermissions.Change);
        foreach (var role in new[] { lead, contributor })
            yield return RbacPermissionEffects.Assign(tenantId, role,
                Badger.Features.Remediation.Contracts.FindingAnalysisPermissions.Revise);
        yield return RbacPermissionEffects.Assign(tenantId, lead,
            Badger.Features.Remediation.Contracts.FindingClosurePermissions.Propose);
        yield return RbacPermissionEffects.Assign(tenantId, lead,
            Badger.Features.Remediation.Contracts.FindingClosurePermissions.Review);
        yield return RbacPermissionEffects.Assign(tenantId, lead,
            Badger.Features.Remediation.Contracts.FindingClosurePermissions.Reopen);
        foreach (var role in new[] { lead, contributor })
            yield return RbacPermissionEffects.Assign(tenantId, role,
                Badger.Features.Workforce.Services.ServiceIdentityPermissions.Record);
        yield return RbacPermissionEffects.Assign(tenantId, lead,
            Badger.Features.Workforce.Services.ServiceIdentityPermissions.Manage);
        yield return RbacPermissionEffects.Assign(tenantId, lead,
            Badger.Features.Workforce.Services.ServiceIdentityPermissions.Review);
        yield return RbacPermissionEffects.Assign(tenantId, lead,
            Badger.Features.Evidence.Services.EvidenceSupportPermissions.Withdraw);
        yield return RbacPermissionEffects.Assign(tenantId, viewer, RbacPermissions.EvidenceArtifactRead);
    }
}
