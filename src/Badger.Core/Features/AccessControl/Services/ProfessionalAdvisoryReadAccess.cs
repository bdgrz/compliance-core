using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AdvisorCollaboration.Aggregates;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.AdvisorCollaboration.Readers;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Readers;
using Badger.Features.Workforce.Models;
namespace Badger.Features.AccessControl.Services;

/// <summary>Checks the existing accepted assignment path for advisory-note reads.</summary>
sealed class ProfessionalAdvisoryReadAccess(IAggregateReader reader, BoundaryReader boundarySources, AdvisorHandoffReader handoffs,
    FirmStaffViews staffViews, ServiceEngagementViews engagements, ITenantActivity tenants,
    IProgramResourceScopeResolver programScopes, TimeProvider clock,
    ITenantMembershipDirectoryReader memberships,
    IAccessGrantPermissionAuthorizer scopedPermissions, IDomainEventReader events)
    : IAdvisorSharedSourceAuthorization, IAdvisorHandoffListAccess
{
    public async ValueTask<bool> CanReadAsync(Uuid tenantId, Uuid programId, Uuid userId,
        CancellationToken ct = default)
    {
        if (tenantId == Uuid.Empty || programId == Uuid.Empty || userId == Uuid.Empty ||
            !await tenants.IsActiveAsync(tenantId, ct).ConfigureAwait(false) ||
            !await programScopes.IsTenantProgramAsync(tenantId, programId, ct).ConfigureAwait(false))
            return false;

        if (await staffViews.FindByUserAsync(userId, ct).ConfigureAwait(false) is not { IsActive: true, Practice: "advisory" } staff ||
            staff.StaffMemberId == Uuid.Empty || staff.Revision <= 0)
            return false;

        var effectiveAt = clock.GetUtcNow();
        var services = await reader.HydrateAsync(new ClientServiceIndependence(tenantId), ct).ConfigureAwait(false);
        var history = await ClientServiceNativeHistory.ReadAsync(events, services, ct).ConfigureAwait(false);
        var currentServices = history.Services.Select(service => service.OperationId).ToArray();
        foreach (var accepted in await engagements.AcceptedAsync(tenantId, ct).ConfigureAwait(false))
        {
            var (engagement, acceptance) = (accepted.Engagement, accepted.Acceptance);
            if (engagement.TenantId != tenantId || engagement.Content.Practice != "advisory" ||
                acceptance.Status != "active" || acceptance.TenantId != tenantId || !acceptance.Rules.IsRatified ||
                !EngagementProfessionalAccess.IsEligible(accepted, currentServices, staff.StaffMemberId, userId,
                    currentRuleVersion: acceptance.Rules.Version, currentDirectoryStaffRevision: staff.Revision,
                    effectiveAt: effectiveAt))
                continue;

            if (await MatchesProgramScopeAsync(tenantId, programId, acceptance, ct).ConfigureAwait(false))
                return true;
        }

        return false;
    }

    public async ValueTask<AdvisorHandoffListVisibility> GetListVisibilityAsync(Uuid tenantId,
        Uuid programId, Uuid userId, CancellationToken ct = default)
    {
        if (tenantId == Uuid.Empty || programId == Uuid.Empty || userId == Uuid.Empty ||
            !await tenants.IsActiveAsync(tenantId, ct).ConfigureAwait(false) ||
            !await programScopes.IsTenantProgramAsync(tenantId, programId, ct)
                .ConfigureAwait(false))
            return AdvisorHandoffListVisibility.Denied;

        var membership = await memberships.GetAsync(tenantId.ToString(), userId, ct)
            .ConfigureAwait(false);
        if (membership is { Affiliation: "client_personnel" } &&
            membership.TenantId == tenantId && membership.UserId == userId &&
            membership.IsActiveOn(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)) &&
            await scopedPermissions.IsAllowedAsync(tenantId, userId,
                RbacIds.Member(tenantId, userId), programId, IProgramReadRequest.ReadPermission, ct)
                .ConfigureAwait(false))
            return AdvisorHandoffListVisibility.Full;

        return await CanReadAsync(tenantId, programId, userId, ct).ConfigureAwait(false) ||
               await CanReadGuestProgramAsync(tenantId, programId, userId, ct)
                   .ConfigureAwait(false)
            ? AdvisorHandoffListVisibility.SharedOnly
            : AdvisorHandoffListVisibility.Denied;
    }

    /// <summary>Draft selections become visible to an assigned Advisor only while actively shared.</summary>
    public async ValueTask<bool> CanReadHandoffAsync(Uuid tenantId, Uuid programId,
        Uuid handoffId, Uuid userId, CancellationToken ct = default)
    {
        if (handoffId == Uuid.Empty)
            return false;
        var assignedAdvisor = await CanReadAsync(tenantId, programId, userId, ct)
            .ConfigureAwait(false);
        var scopedGuest = !assignedAdvisor && await CanReadGuestProgramAsync(tenantId,
            programId, userId, ct).ConfigureAwait(false);
        if (!assignedAdvisor && !scopedGuest)
            return false;

        var handoff = await reader.HydrateAsync(new AdvisorHandoff(tenantId, programId,
            handoffId), ct).ConfigureAwait(false);
        return IsSharedHandoff(handoff, programId);
    }

    /// <summary>Allows source content reads only for an exact selection in an open handoff.</summary>
    public async ValueTask<bool> CanReadSelectedSourceAsync(Uuid tenantId, Uuid programId,
        Uuid handoffId, string sourceFamily, Uuid recordId, Uuid? entryId, Uuid userId,
        CancellationToken ct = default)
    {
        if (!await CanReadHandoffAsync(tenantId, programId, handoffId, userId, ct)
                .ConfigureAwait(false))
            return false;
        var handoff = await handoffs.ReadAsync(tenantId, programId, handoffId, ct).ConfigureAwait(false);
        return handoff.Selection.Any(source => source.SourceFamily == sourceFamily &&
            source.RecordId == recordId && source.EntryId == entryId);
    }

    public async ValueTask<bool> CanReadSelectedSourceAsync(Uuid tenantId, Uuid programId,
        Uuid handoffId, AdvisorRecordVersion sourceVersion, Uuid userId,
        CancellationToken ct = default)
    {
        if (sourceVersion is null || !sourceVersion.HasValidIdentity ||
            !await CanReadHandoffAsync(tenantId, programId, handoffId, userId, ct)
                .ConfigureAwait(false))
            return false;
        var handoff = await handoffs.ReadAsync(tenantId, programId, handoffId, ct).ConfigureAwait(false);
        return handoff.Selection.Contains(sourceVersion);
    }

    /// <summary>An assigned Advisor may correct only their own feedback while it remains shared.</summary>
    public async ValueTask<bool> CanCorrectFeedbackAsync(Uuid tenantId, Uuid programId,
        Uuid handoffId, Uuid feedbackId, Uuid userId, CancellationToken ct = default)
    {
        if (handoffId == Uuid.Empty || feedbackId == Uuid.Empty ||
            !await CanReadHandoffAsync(tenantId, programId, handoffId, userId, ct)
                .ConfigureAwait(false))
            return false;

        var handoff = await reader.HydrateAsync(new AdvisorHandoff(tenantId, programId,
            handoffId), ct).ConfigureAwait(false);
        if (!IsSharedHandoff(handoff, programId))
            return false;
        var thread = await reader.HydrateAsync(new AdvisorFeedbackThread(tenantId, programId, handoffId, feedbackId),
            ct).ConfigureAwait(false);
        return thread.Recorded is { Author: { Kind: "member" } author } &&
               author.Id == RbacIds.Member(tenantId, userId).ToString();
    }

    /// <summary>An assigned Advisor may post only against an exact version in a shared handoff.</summary>
    public async ValueTask<bool> CanRecordFeedbackAsync(Uuid tenantId, Uuid programId,
        Uuid handoffId, AdvisorRecordVersion sourceVersion, Uuid userId,
        CancellationToken ct = default)
    {
        if (handoffId == Uuid.Empty || sourceVersion is null || !sourceVersion.HasValidIdentity ||
            !await CanReadHandoffAsync(tenantId, programId, handoffId, userId, ct)
                .ConfigureAwait(false))
            return false;

        var handoff = await handoffs.ReadAsync(tenantId, programId, handoffId, ct).ConfigureAwait(false);
        return IsSharedHandoff(handoff.Handoff, programId) &&
               handoff.Selection.Contains(sourceVersion);
    }

    bool IsSharedHandoff(AdvisorHandoff handoff, Uuid programId) => handoff.IsCreated &&
        handoff.ProgramId == programId && handoff.Status == AdvisorHandoff.ReadyForReview &&
        handoff.ExpiresOn >= DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    async ValueTask<bool> CanReadGuestProgramAsync(Uuid tenantId, Uuid programId,
        Uuid userId, CancellationToken ct)
    {
        if (tenantId == Uuid.Empty || programId == Uuid.Empty || userId == Uuid.Empty ||
            !await tenants.IsActiveAsync(tenantId, ct).ConfigureAwait(false) ||
            !await programScopes.IsTenantProgramAsync(tenantId, programId, ct)
                .ConfigureAwait(false))
            return false;

        var membership = await memberships.GetAsync(tenantId.ToString(), userId, ct)
            .ConfigureAwait(false);
        if (membership is not { Affiliation: "guest", IsSuspended: false, IsDeprovisioned: false } ||
            membership.TenantId != tenantId || membership.UserId != userId)
            return false;

        var memberId = RbacIds.Member(tenantId, userId);
        return await scopedPermissions.IsAllowedAsync(tenantId, userId, memberId, programId,
            RbacPermissions.TenantAccess, ct).ConfigureAwait(false);
    }

    async ValueTask<bool> MatchesProgramScopeAsync(Uuid tenantId, Uuid programId,
        ServiceEngagementAcceptanceView acceptance, CancellationToken ct)
    {
        try
        {
            if (acceptance.BoundaryId is null && acceptance.BoundaryVersionId is null &&
                acceptance.BoundaryRevision is null && acceptance.BoundaryApprovalDecisionId is null)
                return true;

            if (acceptance.BoundaryId is not { } boundaryId || boundaryId == Uuid.Empty ||
                acceptance.BoundaryVersionId is not { } versionId || versionId == Uuid.Empty ||
                acceptance.BoundaryRevision is not > 0 ||
                acceptance.BoundaryApprovalDecisionId is not { } decisionId || decisionId == Uuid.Empty)
                return false;

            var boundary = await boundarySources.ReadAsync(tenantId, boundaryId, ct).ConfigureAwait(false);
            return boundary.IsCreated && boundary.ProgramId == programId &&
                boundary.IsVersionApproved(versionId, acceptance.BoundaryRevision.Value, decisionId);
        }
        catch (ImmutableContentIntegrityException)
        {
            return false;
        }
    }
}
