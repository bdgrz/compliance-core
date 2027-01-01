using Cntryl.Portia;
using Badger.Features.Retention.Models;
namespace Badger.Features.AuditPackages.Models;

/// <summary>One independent override decision on one exact validation.</summary>
public sealed record AuditPackageValidationOverrideChange(Uuid ValidationId, AuditPackageValidationOverrideView Override);
