using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.Operations.Models;

/// <summary>Immutable scalar reservation authority; actual source facts are resolved from their native revisions.</summary>
public sealed record TypeIICalendarReservationContent(Uuid OperationId, Uuid PeriodId, TypeIIRangeReservationState State,
    TypeIIRangeOperationKind Kind, ObservationRange? Range, long Generation, Uuid? PriorOperationId,
    long? AuthorizationRevision, long? SettlementRevision)
{
    public string? AuthorizationBindingSha256 { get; init; }
    public string? SettlementBindingSha256 { get; init; }
    public bool IsLive => State is TypeIIRangeReservationState.Pending or TypeIIRangeReservationState.Active;
}
