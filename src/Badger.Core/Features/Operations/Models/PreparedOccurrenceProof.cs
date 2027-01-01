using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Projections;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Models;
namespace Badger.Features.Operations.Models;

/// <summary>The actor, performer, snapshot, current occurrence view and plan an occurrence proof is decided on.</summary>
sealed record PreparedOccurrenceProof(OperationsActor Actor, OperatingHolder Performer,
    IReadOnlyDictionary<Uuid, DateOnly?> Windows, ControlOperationsSnapshot Snapshot,
    ControlOccurrenceView Current, ControlOperatingPlanView Plan);
