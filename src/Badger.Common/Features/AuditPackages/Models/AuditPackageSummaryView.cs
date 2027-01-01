using Cntryl.Portia;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AuditPackages.Models;

/// <summary>Packages for the authorized engagement or period.</summary>
public sealed record AuditPackageSummaryView(Uuid TenantId, Uuid ProgramId, Uuid AuditPackageId, string Name, string Status, DateTimeOffset UpdatedAt);
