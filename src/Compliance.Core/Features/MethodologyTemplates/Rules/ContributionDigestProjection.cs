using Bdgrz.Compliance.Features.MethodologyTemplates.Models;
using Cntryl.Portia;

namespace Bdgrz.Compliance.Features.MethodologyTemplates.Rules;

// Property names and order are the retained anonymous-object digest contract.
sealed record ContributionDigestProjection(
    Uuid TenantId,
    Uuid ContributionId,
    string Status,
    long Revision,
    Uuid SourceRecordId,
    long SourceRecordVersion,
    MethodologyTemplateRecordContent ProposedContent,
    string DeidentificationRationale,
    Uuid ProposedByMemberId,
    string ProposedByDisplay,
    DateTimeOffset ProposedAt,
    MethodologyTemplateReviewView? Review,
    Uuid? AcceptanceId,
    string? AcceptanceRationale,
    Uuid? AcceptedByMemberId,
    string? AcceptedByDisplay,
    DateTimeOffset? AcceptedAt,
    Uuid ActorMemberId,
    string ActorDisplay,
    DateTimeOffset UpdatedAt)
{
    public static ContributionDigestProjection From(MethodologyTemplateContributionView state) => new(
        state.TenantId, state.ContributionId, state.Status, state.Revision, state.SourceRecordId,
        state.SourceRecordVersion, state.ProposedContent, state.DeidentificationRationale,
        state.ProposedByMemberId, state.ProposedByDisplay, state.ProposedAt, state.Review,
        state.AcceptanceId, state.AcceptanceRationale, state.AcceptedByMemberId,
        state.AcceptedByDisplay, state.AcceptedAt, state.ActorMemberId, state.ActorDisplay, state.UpdatedAt);
}
