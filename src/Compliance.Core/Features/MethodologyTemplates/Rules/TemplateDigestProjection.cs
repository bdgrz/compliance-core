using System.Text.Json.Serialization;
using Bdgrz.Compliance.Features.MethodologyTemplates.Models;
using Cntryl.Portia;

namespace Bdgrz.Compliance.Features.MethodologyTemplates.Rules;

// Lowercase property names and order are the retained anonymous-object digest contract.
sealed record TemplateDigestProjection(
    [property: JsonPropertyName("templateId")] Uuid TemplateId,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("versions")] IReadOnlyList<MethodologyTemplateVersionView> Versions,
    [property: JsonPropertyName("retirementRationale")] string? RetirementRationale,
    [property: JsonPropertyName("retiredEffectiveOn")] DateOnly? RetiredEffectiveOn);
