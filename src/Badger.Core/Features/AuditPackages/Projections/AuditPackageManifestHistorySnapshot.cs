using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AuditPackages.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AuditPackages.Projections;

/// <summary>Verified read/preparation history; collections are never stored in Aggregate command state.</summary>
public sealed class AuditPackageManifestHistorySnapshot
{
    internal AuditPackageManifestHistorySnapshot(AuditPackageManifest owner, IReadOnlyList<DomainEvent> facts,
        IReadOnlyDictionary<long, ImmutableContentRef> versions, IReadOnlySet<long> frozen)
    {
        Owner = owner;
        Facts = Array.AsReadOnly(facts.ToArray());
        Cut = AuditPackagePreparedCut.Capture(owner);
        _versions = versions;
        _frozen = frozen;
    }
    readonly IReadOnlyDictionary<long, ImmutableContentRef> _versions;
    readonly IReadOnlySet<long> _frozen;
    internal AuditPackageManifest Owner { get; }
    internal AuditPackagePreparedCut Cut { get; }
    public IReadOnlyList<DomainEvent> Facts { get; }
    public ImmutableContentRef? VersionContent(long version) => _versions.GetValueOrDefault(version);
    public bool IsFrozen(long version) => _frozen.Contains(version);
    public DomainEvent? FactById(Uuid eventId) => Facts.FirstOrDefault(fact => fact.Metadata.EventId == eventId);
}
