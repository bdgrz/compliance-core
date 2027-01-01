using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Versioning.Contracts;

/// <summary>Each owning context contributes change impact in its own terms.</summary>
public interface IImpactContributor<TSubject, TChange, TContribution>
{
    string Context { get; }

    ValueTask<Result<TContribution>> ContributeAsync(TSubject subject,
        IReadOnlyList<TChange> changes, CancellationToken ct);
}
