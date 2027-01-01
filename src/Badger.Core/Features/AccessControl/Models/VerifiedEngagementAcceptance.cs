using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Boundaries.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Models;

/// <summary>
///     Server-side source evidence for acceptance. This is returned by a trusted evidence reader and is never
///     accepted from a caller-facing request; the configured reader must prove current partner-duty authority,
///     current source snapshots, and applicable ratified rules for the exact tenant and engagement.
/// </summary>
public sealed record VerifiedEngagementAcceptance(Uuid TenantId, Uuid EngagementId,
    long ReviewedDraftRevision, Uuid ReviewTaskId, Uuid PartnerStaffMemberId, Uuid PartnerUserId,
    string AuthorityReference, string? PartnerEvaluationReference, Uuid ManagementAcknowledgementId,
    BoundaryVersionView? Boundary, BoundaryDecisionView? BoundaryApproval,
    IReadOnlyList<FirmStaffMemberView> CurrentStaff, FirmStaffMemberView CurrentPartner, long PartnerDutyRevision,
    DateTimeOffset PartnerAuthorityVerifiedAt, PartnerIndependenceEvaluationView? PartnerEvaluation = null);

/// <summary>Trusted server-side evidence resolved for one exact draft; never populated from request body fields.</summary>
public sealed record ServiceEngagementAcceptanceEvidence(VerifiedEngagementAcceptance Proof,
    IndependenceRuleVersionView RatifiedRules);
