using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Models;

/// <summary>One exact baseline and episode/root selection for executor rehydration; no history is retained in command authority.</summary>
public sealed record LoadedGuard(Uuid TenantId, Uuid SelectedCommandId, GuardBaseline Baseline,
    ImmutableContentRef? BaselineRef, Uuid SelectedEpisode = default, Uuid SelectedRoot = default)
{
    public TenantManagerGuard Guard { get; internal set; } = new(TenantId, SelectedCommandId, Baseline, SelectedEpisode, SelectedRoot);
    public TenantManagerGuard Create() => new(TenantId, SelectedCommandId, Baseline, SelectedEpisode, SelectedRoot);
}
