using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Operations.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Operations.Models;

/// <summary>
///     The complete, immutable selection of one generation: every selected occurrence in canonical identity order,
///     with no count cap.
/// </summary>
public sealed record ControlOccurrenceSelectionManifest(IReadOnlyList<ControlOccurrenceSelection> Selections)
{
    /// <summary>Schema of the content written to the immutable store.</summary>
    public const string Schema = "DueControlOccurrencesGenerated.CreationIntentManifest.v1";
}
