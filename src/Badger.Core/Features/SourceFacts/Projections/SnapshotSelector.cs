using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Controls.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SourceFacts.Readers;
namespace Badger.Features.SourceFacts.Projections;

/// <summary>
/// A global area, or one resource inside an area, scanned across every realm. The reader keeps only the requested
/// realm's records; the selector itself never names a realm because Fitz continuation tokens are global-only.
/// </summary>
public sealed record SnapshotSelector(string Area, string? Resource = null)
{
    /// <summary>The global route sent to the broker for this selector.</summary>
    public string Route
    {
        get
        {
            Validate(Area, nameof(Area));
            if (Resource is not null)
                Validate(Resource, nameof(Resource));
            return $"stream://*/{Area}/{Resource ?? "*"}";
        }
    }

    static void Validate(string segment, string name)
    {
        if (string.IsNullOrWhiteSpace(segment) || segment.Contains('/', StringComparison.Ordinal) ||
            segment.Contains('*', StringComparison.Ordinal))
            throw new ArgumentException("A selector segment must be a concrete name.", name);
    }
}
