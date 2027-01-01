using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Events;
namespace Badger.Features.Operations.Projections;

/// <summary>Current live ranges and only the terminal operations explicitly selected for this read.</summary>
public sealed class TypeIICalendarReadSnapshot(TypeIIObservationCalendar owner, TypeIICalendarAuthority authority,
    TypeIICalendarRules rules, IReadOnlyList<TypeIICalendarHistoryRead> history, IReadOnlyDictionary<long, DomainEvent> facts)
{
    public TypeIIObservationCalendar Owner { get; } = owner;
    public TypeIICalendarAuthority Authority { get; } = authority;
    public TypeIICalendarRules Rules { get; } = rules;
    public IReadOnlyList<TypeIICalendarHistoryRead> History { get; } = history;
    public long Revision => Owner.Revision;
    public long ReservationGeneration => Owner.ReservationGeneration;
    public EventStreamAddress Stream => Owner.Stream;
    public IReadOnlyCollection<TypeIIRangeReservation> Reservations => Rules.Reservations.Select(Compose).ToArray();
    public TypeIIRangeReservation? Find(Uuid root) => Rules.Find(root) is { } value ? Compose(value) : null;
    public TypeIIRangeReservation? FindByAuthorization(Uuid eventId) => Reservations.FirstOrDefault(value => value.AuthorizedFact?.Metadata.EventId == eventId);
    public TypeIIRangeReservation? FindOverlap(Uuid period, ObservationRange range) => Rules.FindOverlap(period, range) is { } value ? Compose(value) : null;
    TypeIIRangeReservation Compose(TypeIICalendarReservationContent value) => new(value.OperationId, value.PeriodId, value.State,
        value.Kind, value.Range, value.Generation, value.PriorOperationId,
        value.AuthorizationRevision is { } authorized ? (TypeIIPeriodRangeAuthorized)facts[authorized] : null,
        value.SettlementRevision is { } settled ? (TypeIIPeriodRangeSettled)facts[settled] : null);
}
