using Cntryl.Portia;
using Badger.Features.Policies.Models;
namespace Badger.Features.Applications.Rules;

sealed record ApplicationPolicyReferenceContent(string Title,
    IReadOnlyList<PolicyApplicabilityReference> Applicability);

sealed record ApplicationPolicyReferenceState(Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    string Identifier, long Revision, ApplicationPolicyReferenceContent? DraftContent,
    string? DraftContentSha256, long? DraftPredecessorVersion,
    ApplicationPolicyReferenceContent? CurrentContent, long? CurrentVersion,
    DateOnly? CurrentEffectiveFrom, DateOnly? PendingRetirementEffectiveUntil, bool Retired,
    int HistoricalUnresolvedReferenceCount, int UnresolvedReferenceCount);

sealed record ApplicationPolicyReferenceCoverage(Uuid TenantId, long UnresolvedReferenceCount);
