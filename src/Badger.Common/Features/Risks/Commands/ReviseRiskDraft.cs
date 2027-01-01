using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.MethodologyTemplates.Models;
namespace Badger.Features.Risks.Commands;

[Discriminator("bdgrz.risk.draft.revise", 1)]
public sealed record ReviseRiskDraft(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid RiskId,
    long ExpectedRevision, string Title, string Scenario, string PotentialEffect,
    string? SourceNote = null) : IRequest,
    IProgramScopedRequest, IClientManagementMutationRequest, ICallable, IIdentifiedRequest
{
    public MethodologyTemplateEntryProvenance? TemplateOrigin { get; init; }
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
