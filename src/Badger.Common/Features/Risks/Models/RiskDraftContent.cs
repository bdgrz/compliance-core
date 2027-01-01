using Badger.Features.MethodologyTemplates.Models;

namespace Badger.Features.Risks.Models;

public sealed record RiskDraftContent(string Title, string Scenario,
    string PotentialEffect, string? SourceNote)
{
    public MethodologyTemplateEntryProvenance? TemplateOrigin { get; init; }
}
