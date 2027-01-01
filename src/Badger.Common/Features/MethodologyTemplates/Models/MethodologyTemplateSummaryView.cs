using Cntryl.Portia;
namespace Badger.Features.MethodologyTemplates.Models;

/// <summary>Published templates visible to authorized tenant administrators.</summary>
public sealed record MethodologyTemplateSummaryView(Uuid TenantId, Uuid ProgramId, Uuid MethodologyTemplateId, string Name, string Status, DateTimeOffset UpdatedAt);
