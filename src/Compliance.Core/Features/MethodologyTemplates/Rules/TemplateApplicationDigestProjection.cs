using Bdgrz.Compliance.Features.MethodologyTemplates.Models;
using Cntryl.Portia;

namespace Bdgrz.Compliance.Features.MethodologyTemplates.Rules;

// Property names and order are the retained anonymous-object digest contract.
sealed record TemplateApplicationDigestProjection(
    Uuid TenantId,
    Uuid ProgramId,
    Uuid TemplateApplicationId,
    string Status,
    long Revision,
    Uuid TemplateId,
    Uuid TemplateVersionId,
    long TemplateVersionNumber,
    string TemplateContentSha256,
    string ApplicationKey,
    MethodologyTemplateVersionView SourceVersion,
    IReadOnlyList<TemplateApplicationDraftView> Drafts,
    IReadOnlyList<TemplateApplicationSuccessorProposalView> SuccessorProposals,
    IReadOnlyList<TemplateApplicationSuccessorDecisionView> SuccessorDecisions,
    bool IsActivated,
    Uuid RequestedByMemberId,
    string RequestedByDisplay,
    DateTimeOffset RequestedAt,
    Uuid ActorMemberId,
    string ActorDisplay,
    DateTimeOffset UpdatedAt)
{
    public static TemplateApplicationDigestProjection From(TemplateApplicationView state) => new(
        state.TenantId, state.ProgramId, state.TemplateApplicationId, state.Status, state.Revision,
        state.TemplateId, state.TemplateVersionId, state.TemplateVersionNumber, state.TemplateContentSha256,
        state.ApplicationKey, state.SourceVersion, state.Drafts, state.SuccessorProposals,
        state.SuccessorDecisions, state.IsActivated, state.RequestedByMemberId, state.RequestedByDisplay,
        state.RequestedAt, state.ActorMemberId, state.ActorDisplay, state.UpdatedAt);
}
