using Cntryl.Portia;
namespace Badger.Features.SystemDescription.Models;

/// <summary>Records and baseline references affected by a proposed successor.</summary>
public sealed record SystemDescriptionImpactPreview(Uuid TenantId, Uuid ProgramId, string Summary, IReadOnlyList<Uuid> AffectedRecordIds, DateTimeOffset CalculatedAt);
