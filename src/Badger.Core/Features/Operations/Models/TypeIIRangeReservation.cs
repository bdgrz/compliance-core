using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Operations.Events;
namespace Badger.Features.Operations.Models;

/// <summary>
///     One reservation of the program calendar, keyed by its root operation. <paramref name="Generation" /> is the
///     calendar's own monotonic counter at the grant (zero for a fence). A fence has no range.
/// </summary>
public sealed record TypeIIRangeReservation(Uuid OperationId, Uuid PeriodId, TypeIIRangeReservationState State,
    TypeIIRangeOperationKind Kind, ObservationRange? Range, long Generation, Uuid? PriorOperationId,
    TypeIIPeriodRangeAuthorized? AuthorizedFact, TypeIIPeriodRangeSettled? SettledFact)
{
    /// <summary>True while the range blocks overlapping ranges of other periods.</summary>
    public bool IsLive => State is TypeIIRangeReservationState.Pending or TypeIIRangeReservationState.Active;
}
