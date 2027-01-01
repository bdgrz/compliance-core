using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Retention.Commands;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Workforce.Models;
namespace Badger.Features.AccessControl.Services;

/// <summary>
///     Whether the active acceptance of an engagement still grants a staff member professional access. Authority
///     reads the current service history, rules and directory authoritatively: a changed service epoch makes an old
///     acceptance ineligible immediately, and a directory receipt only ever denies.
/// </summary>
public static class EngagementProfessionalAccess
{
    /// <summary>True when the accepted snapshot of <paramref name="accepted" /> grants this staff member access now.</summary>
    public static bool IsEligible(AcceptedEngagement accepted, IReadOnlyCollection<Uuid> currentServiceRecordIds,
        Uuid staffMemberId, Uuid userId, long currentRuleVersion, long currentDirectoryStaffRevision,
        DateTimeOffset effectiveAt)
    {
        ArgumentNullException.ThrowIfNull(accepted);
        ArgumentNullException.ThrowIfNull(currentServiceRecordIds);
        var (engagement, acceptance) = (accepted.Engagement, accepted.Acceptance);
        var day = DateOnly.FromDateTime(effectiveAt.UtcDateTime);
        return acceptance.Status == "active" && acceptance.RecordedAt <= effectiveAt &&
            engagement.Status != "closed" && engagement.RecordedAt <= effectiveAt &&
            day >= engagement.Content.PeriodStart &&
            (engagement.Content.PeriodEnd is null || day <= engagement.Content.PeriodEnd) &&
            acceptance.Rules.Version == currentRuleVersion &&
            !accepted.DeniedByReceipt.Any(denied => denied.StaffMemberId == staffMemberId && denied.UserId == userId) &&
            CompleteFacts(acceptance.CompleteServiceHistory.Select(service => service.ServiceRecordId).ToArray(),
                currentServiceRecordIds) &&
            acceptance.Assignments.Any(staff => staff.IsCurrent && staff.StaffMemberId == staffMemberId &&
                staff.UserId == userId && staff.AssignedAt <= effectiveAt && EffectiveFrom(staff) <= day &&
                staff.DirectoryStaffRevision == currentDirectoryStaffRevision);
    }

    static bool CompleteFacts(Uuid[] accepted, IReadOnlyCollection<Uuid> current) =>
        accepted.Distinct().Count() == accepted.Length && accepted.Length == current.Count &&
        accepted.ToHashSet().SetEquals(current);

    static DateOnly EffectiveFrom(EngagementActualAssignmentView staff) => staff.EffectiveFrom == default
        ? DateOnly.FromDateTime(staff.AssignedAt.UtcDateTime)
        : staff.EffectiveFrom;
}
