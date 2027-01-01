using System.Security.Claims;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Cntryl.Portia;
namespace Badger.Features.Changes.Services;

/// <summary>Enforces the internal visibility rule for restricted change and incident records.</summary>
public sealed class RestrictedComplianceRecordVisibility(IPermissionAuthorizer permissions)
{
    static readonly HashSet<string> HandlingClasses = [with(StringComparer.Ordinal), "public", "internal", "confidential", "restricted"];

    public async ValueTask<bool> CanReadAsync(Uuid tenantId, ClaimsPrincipal actor,
        string? handlingClass, IReadOnlyCollection<Uuid> assessorMemberIds,
        CancellationToken ct = default) => await CanAccessAsync(tenantId, actor, handlingClass,
            assessorMemberIds, RbacPermissions.ComplianceRecordRestrictedRead, ct).ConfigureAwait(false);

    public async ValueTask<bool> CanEditAsync(Uuid tenantId, ClaimsPrincipal actor,
        string? handlingClass, IReadOnlyCollection<Uuid> assessorMemberIds,
        CancellationToken ct = default) => await CanAccessAsync(tenantId, actor, handlingClass,
            assessorMemberIds, RbacPermissions.ComplianceRecordRestrictedWrite, ct).ConfigureAwait(false);

    async ValueTask<bool> CanAccessAsync(Uuid tenantId, ClaimsPrincipal actor,
        string? handlingClass, IReadOnlyCollection<Uuid> assessorMemberIds, string permission,
        CancellationToken ct)
    {
        if (tenantId == Uuid.Empty || !HandlingClasses.Contains(handlingClass ?? ""))
            return false;
        if (handlingClass != "restricted")
            return true;
        if (!UserIdentityClaims.TryGetBdgrzSubject(actor, out var userId) || assessorMemberIds is null)
            return false;

        var memberId = RbacIds.Member(tenantId, userId);
        return assessorMemberIds.Contains(memberId) ||
            await permissions.IsAllowedAsync(tenantId, userId, memberId,
                permission, ct).ConfigureAwait(false);
    }
}
