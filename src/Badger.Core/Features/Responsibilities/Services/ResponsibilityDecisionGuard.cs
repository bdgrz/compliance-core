using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Controls.Services;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Responsibilities.Services;

public static class ResponsibilityDecisionGuard
{
    public static CommandFailure? Validate(ResponsibilitySet set, ResponsibilityScope scope,
        Uuid memberId, ResponsibilityType decisionType, DateTimeOffset at,
        bool isRecordAuthor, SeparationOfDutiesWaiver? waiver)
    {
        return ValidateCore(set, scope, memberId, decisionType, at, isRecordAuthor, waiver is not null,
            exact => waiver?.TenantId == set.TenantId && waiver.Allows(exact, memberId, at));
    }

    public static CommandFailure? ValidateAuthorized(ResponsibilitySet set, ResponsibilityScope scope,
        Uuid memberId, ResponsibilityType decisionType, DateTimeOffset at,
        bool isRecordAuthor, SeparationOfDutiesWaiverProof? waiver)
    {
        return ValidateCore(set, scope, memberId, decisionType, at, isRecordAuthor, waiver is not null,
            exact => waiver is not null && Badger.Features.Controls.Services.ControlWaiverProof.Allows(waiver,
                set.TenantId, exact, memberId, at));
    }

    static CommandFailure? ValidateCore(ResponsibilitySet set, ResponsibilityScope scope,
        Uuid memberId, ResponsibilityType decisionType, DateTimeOffset at,
        bool isRecordAuthor, bool hasWaiver, Func<SeparationOfDutiesWaiverScope, bool> authorizes)
    {
        ArgumentNullException.ThrowIfNull(set);
        if (decisionType is not (ResponsibilityType.AssignedReviewer or
            ResponsibilityType.PolicyApprover))
            return CommandFailure.InvalidContent(
                "A responsibility decision must be a review or policy approval.");
        var proposed = new ResponsibilityAssignmentView(set.TenantId, Uuid.Empty, memberId,
            decisionType, scope, at, Uuid.Empty, at, at.AddTicks(1), null, Uuid.Empty, []);
        var conflicts = ResponsibilityConflictPolicy.FindConflicts(set.ReadAssignments(), proposed);
        var action = decisionType == ResponsibilityType.AssignedReviewer
            ? SeparationOfDutiesActions.Review
            : SeparationOfDutiesActions.Approve;
        if (conflicts.Count > 0)
        {
            var exactScope = new SeparationOfDutiesWaiverScope(scope.RecordType, scope.RecordId,
                scope.VersionId, scope.Revision, action);
            return authorizes(exactScope)
                ? null
                : CommandFailure.ActorProhibited(
                    "The member has a conflicting responsibility and requires an active exact-scope waiver.");
        }
        return isRecordAuthor || !hasWaiver
            ? null
            : CommandFailure.ActorProhibited(
                "A separation-of-duties waiver may only be used for a current conflict.");
    }
}
