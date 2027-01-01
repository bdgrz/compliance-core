using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Projections;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Controls.Contracts;

/// <summary>
///     An owning context's bounded, tenant-scoped contribution to a Control successor or
///     retirement impact preview. Contexts without a registered contributor are reported as
///     unlinked because no record in them can reference a Control yet.
/// </summary>
public interface IControlImpactContributor :
    IImpactContributor<ControlReadSnapshot, ControlChange, ControlImpactContribution>;
