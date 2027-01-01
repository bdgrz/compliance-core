using Badger.Features.MethodologyTemplates.Models;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Commands;

/// <summary>Creates the risk under its authored UUIDv5 tenant/program/normalized-identifier identity; mismatches are rejected.</summary>
[Discriminator("bdgrz.risk.draft.create", 1)]
public sealed record CreateRiskDraft(Uuid RiskId, Uuid TenantId, Uuid ProgramId, string Identifier,
    string Title, string Scenario, string PotentialEffect, string? SourceNote = null)
    : IRequest<RiskRegistration>, IProgramScopedRequest, IClientManagementMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => RiskId;

    /// <summary>The exact published source entry, when created by an admitted template application.</summary>
    public MethodologyTemplateEntryProvenance? TemplateOrigin { get; init; }
}
