using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Exports.Commands;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessControl.Projections;

/// <summary>Complete verified client service and evaluation history, composed outside current authority.</summary>
public sealed class ClientServiceHistorySnapshot(ClientServiceIndependence owner,
    IReadOnlyList<NonattestServiceRecorded> services, IReadOnlyList<ClientIndependenceEvaluationAdmitted> admissions)
{
    public ClientServiceIndependence Owner { get; } = owner;
    public IReadOnlyList<NonattestServiceRecorded> Services { get; } = services;
    public IReadOnlyList<ClientIndependenceEvaluationAdmitted> Admissions { get; } = admissions;
    public ClientIndependenceEvaluationAdmitted? AdmissionOf(Uuid id) => Admissions.SingleOrDefault(value => value.Operation.LogicalId == id);
}
