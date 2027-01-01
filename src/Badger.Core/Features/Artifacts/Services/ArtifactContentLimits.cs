using Badger.Features.AccessControl.Models;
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
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Artifacts.Services;

/// <summary>
/// Storage bounds accepted in ADR 0006.
/// </summary>
public static class ArtifactContentLimits
{
    /// <summary>The maximum artifact content length, 256 MiB.</summary>
    public const long MaxContentLength = 256L * 1024 * 1024;

    /// <summary>The longest lifetime of an issued delivery location.</summary>
    public static readonly TimeSpan MaxDeliveryLifetime = TimeSpan.FromMinutes(5);
}
