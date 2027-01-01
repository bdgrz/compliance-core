using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Models;

/// <summary>
///     The complete server-side evidence an acceptance or staff assignment relied on at admission, retained as
///     immutable content. Nothing in it is supplied by a caller as policy: every item was read from its authoritative
///     owner. <paramref name="Proof" /> and <paramref name="Rules" /> are set for an acceptance;
///     <paramref name="AssignedStaff" /> for a positive staff assignment.
/// </summary>
public sealed record EngagementAcceptanceEvidence(ServiceEngagementView Engagement,
    IReadOnlyList<NonattestServiceView> Services, FirmStaffMemberView PartnerStaff,
    FirmProfessionalDutyDesignationView PartnerDesignation, long PartnerDutyContinuityStartRevision,
    string DecisionCode, string EvaluationOutcome, IReadOnlyList<Uuid> ConsideredServiceRecordIds,
    VerifiedEngagementAcceptance? Proof, IndependenceRuleVersionView? Rules, FirmStaffMemberView? AssignedStaff);
