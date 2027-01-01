using Cntryl.Portia;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Exports.Commands;
namespace Badger.Features.AccessControl.Services;

/// <summary>
///     The permanent person-practice wall, read from the practice commitment owners. A person is both a staff member
///     and a canonical user, and a commitment of either subject binds the person: nobody who ever served one practice
///     for a client can serve the opposite one. Every read hydrates only the subjects it asks about, so no
///     client-wide history is read and no count bounds the wall.
/// </summary>
public sealed class PracticeIndependenceWall(IAggregateReader reader, IDomainEventReader events)
{
    /// <summary>
    ///     Decides whether a candidate assignment is allowed: it is refused when the staff member or the canonical
    ///     user permanently serves the opposite practice for the client.
    /// </summary>
    public async ValueTask<IndependenceDecision> CanAssignAsync(Uuid tenantId, EngagementAssignment candidate,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (tenantId == Uuid.Empty || candidate.ClientTenantId != tenantId || candidate.EngagementId == Uuid.Empty ||
            candidate.FirmStaffMemberId == Uuid.Empty || candidate.UserId == Uuid.Empty ||
            !Enum.IsDefined(candidate.Practice))
            return new IndependenceDecision(IndependenceDecisionCode.AssignmentInvalid);
        var practice = EngagementAcceptanceEffects.PracticeOf(candidate.Practice);
        var staff = await reader.HydrateAsync(new PracticeIndependenceCommitment(tenantId, PracticeSubjectKind.Staff,
            candidate.FirmStaffMemberId), ct).ConfigureAwait(false);
        var user = await reader.HydrateAsync(new PracticeIndependenceCommitment(tenantId,
            PracticeSubjectKind.CanonicalUser, candidate.UserId), ct).ConfigureAwait(false);
        var conflicting = new[] { staff, user }.FirstOrDefault(subject => subject.Practice is { } served &&
            served != practice);
        return conflicting is null
            ? IndependenceDecision.Allow
            : new IndependenceDecision(IndependenceDecisionCode.PersonPracticeConflict,
                ruleId: IndependenceCompartments.PersonExclusivityRuleId,
                conflictingAssignment: new EngagementAssignment(tenantId,
                    conflicting.FirstCommitment!.EngagementId, candidate.FirmStaffMemberId, candidate.UserId,
                    ServiceEngagementRules.PracticeOf(conflicting.Practice!)));
    }

    /// <summary>
    ///     The permanent assignments of a canonical user for a client, one per commitment. Only the practice and the
    ///     client are meaningful to the denial-only guards that read them.
    /// </summary>
    public async ValueTask<IReadOnlyList<EngagementAssignment>> AssignmentsOfUserAsync(Uuid tenantId, Uuid userId,
        CancellationToken ct = default)
    {
        if (tenantId == Uuid.Empty || userId == Uuid.Empty)
            return [];
        var user = await reader.HydrateAsync(new PracticeIndependenceCommitment(tenantId,
            PracticeSubjectKind.CanonicalUser, userId), ct).ConfigureAwait(false);
        var history = await PracticeCommitmentHistory.ReadAsync(events, user, ct).ConfigureAwait(false);
        return history.Assignments();
    }

    /// <summary>True when the canonical user permanently serves exactly this practice for the client.</summary>
    public async ValueTask<bool> ServesAsync(Uuid tenantId, Uuid userId, EngagementPractice practice,
        CancellationToken ct = default)
    {
        if (tenantId == Uuid.Empty || userId == Uuid.Empty)
            return false;
        var user = await reader.HydrateAsync(new PracticeIndependenceCommitment(tenantId,
            PracticeSubjectKind.CanonicalUser, userId), ct).ConfigureAwait(false);
        return user.Serves(EngagementAcceptanceEffects.PracticeOf(practice));
    }
}
