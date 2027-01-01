using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Evidence.Models;
using Badger.Features.UserIdentities.Readers;
namespace Badger.Features.AccessControl.Readers;

/// <summary>
///     Resolves professional authority only from explicit current duty evidence on the designation owner of the
///     subject, duty and scope, and the active canonical directory. Nothing is read from a firm-wide catalog.
/// </summary>
sealed class ProfessionalDutyAuthorityReader(IAggregateReader reader, FirmStaffViews staffViews,
    IPlatformUserDirectoryReader users, IFirmProfessionalDutyAssertionVerifier assertions,
    ProfessionalDutyReader dutyViews, TimeProvider clock)
{
    public async ValueTask<CurrentProfessionalDuty?> ReadCurrentAsync(Uuid userId, string duty,
        Uuid? tenantId, CancellationToken ct)
    {
        if (userId == Uuid.Empty || !ProfessionalDutyRules.IsSupportedDutyScope(duty, tenantId) ||
            !await users.ExistsAsync(userId, ct).ConfigureAwait(false))
            return null;
        if (await staffViews.FindByUserAsync(userId, ct).ConfigureAwait(false) is not { IsActive: true } staff)
            return null;
        var owner = await reader.HydrateAsync(new FirmProfessionalDutyDesignation(userId, duty, tenantId), ct)
            .ConfigureAwait(false);
        if (owner.LatestContent is null)
            return null;
        FirmProfessionalDutyDesignationView? designation;
        try
        {
            designation = await dutyViews.ReadCurrentAsync(owner, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException)
        {
            return null;
        }

        var now = clock.GetUtcNow();
        if (designation is null || !designation.IsActive || designation.AuthorityStatus != "active" || designation.UserId != userId ||
            designation.Duty != duty || designation.TenantId != tenantId || designation.DesignatedAt > now ||
            designation.NotBefore > now || designation.ExpiresAt <= now ||
            designation.StaffMemberId != staff.StaffMemberId || designation.DirectoryStaffRevision != staff.Revision)
            return null;
        if (!assertions.TryVerify(owner.LatestSignedAssertion, now, out var evidence) || evidence.Status != "active" ||
            evidence.AssertionId != designation.AssertionId || evidence.DesignationId != designation.DesignationId ||
            evidence.UserId != designation.UserId || evidence.Duty != designation.Duty ||
            evidence.TenantId != designation.TenantId || evidence.Issuer != designation.AuthorityIssuer ||
            evidence.AuthorityRevision != designation.AuthorityRevision ||
            evidence.SupersedesAssertionId != designation.SupersedesAssertionId ||
            evidence.IssuedAt != designation.AssertionIssuedAt || evidence.NotBefore != designation.NotBefore ||
            evidence.ExpiresAt != designation.ExpiresAt || evidence.EvidenceDigest != designation.EvidenceDigest)
            return null;
        return designation.ContinuityStartRevision is > 0 and var revision && revision <= designation.Revision
            ? new CurrentProfessionalDuty(staff, designation, revision)
            : null;
    }
}
