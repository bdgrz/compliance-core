using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Events;
namespace Badger.Features.AccessControl.Projections;

/// <summary>Verified complete designation receipts composed outside compact current authority.</summary>
public sealed class ProfessionalDutyHistorySnapshot(IReadOnlyList<DomainEvent> facts,
    IReadOnlyDictionary<Uuid, ProfessionalDutyChangeAccepted> accepted, IReadOnlyDictionary<Uuid, DomainEvent> terminal)
{
    public IReadOnlyList<DomainEvent> Facts { get; } = facts;
    public ProfessionalDutyChangeAccepted? AcceptedFor(Uuid root) => accepted.GetValueOrDefault(root);
    public DomainEvent? TerminalFor(Uuid root) => terminal.GetValueOrDefault(root);
    public bool Matches(DomainEvent candidate) => candidate.Metadata is not null && Facts.Any(actual =>
        actual.GetType() == candidate.GetType() && actual.Equals(candidate) && actual.Metadata == candidate.Metadata);
}
