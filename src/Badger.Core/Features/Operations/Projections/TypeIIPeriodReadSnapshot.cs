using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Events;
namespace Badger.Features.Operations.Projections;

/// <summary>Verified immutable read composition at the hydrated owner's exact native sequence.</summary>
public sealed class TypeIIPeriodReadSnapshot(TypeIIPeriod owner, TypeIIPeriodRules rules,
    IReadOnlyList<DomainEvent> facts)
{
    public TypeIIPeriod Owner { get; } = owner;
    public TypeIIPeriodRules Rules { get; } = rules;
    public Uuid Id => Owner.Id;
    public EventStreamAddress Stream => Owner.Stream;
    public long Revision => Owner.Revision;
    public DomainEvent? Pending => Owner.Pending;
    public Uuid? PendingOperationId => Owner.PendingOperationId;
    public TypeIIPeriodCalendarAuthorization? CalendarAuthorization => Owner.CalendarAuthorization;
    public TypeIIPeriodView? View => Rules.Current;
    public IReadOnlyList<DueControlOccurrencesGenerated> OccurrenceGenerations => Rules.OccurrenceGenerations;
    public DomainEvent? AcceptedFor(Uuid operationId) => facts.FirstOrDefault(value => value switch
    {
        TypeIIPeriodOpeningAccepted opening => opening.Operation.RootOperationId == operationId,
        TypeIIPeriodAmendmentAccepted amendment => amendment.Operation.RootOperationId == operationId,
        _ => false,
    });
    public DomainEvent? TerminalFor(Uuid operationId) => facts.FirstOrDefault(value => value is
        ObservationPeriodStarted or ObservationPeriodAmended or TypeIIPeriodOpeningRejected or TypeIIPeriodAmendmentCanceled &&
        value is Badger.Features.NativeOperations.Contracts.INativeOperationFact fact && fact.Operation.RootOperationId == operationId);
    public DomainEvent? FactById(Uuid eventId) => facts.FirstOrDefault(value => value.Metadata?.EventId == eventId);
}
