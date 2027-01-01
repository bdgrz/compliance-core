using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.Operations.Models;

/// <summary>
///     The frozen terms of one opening or amendment, persisted by the period before the calendar is touched. An
///     opening has no prior grant and no old range; an amendment holds the old range through its exact prior grant
///     and reserves the new one under <paramref name="NewReservationKey" />. Every receiver copies the header.
/// </summary>
public sealed record TypeIIRangeIntent(DurableIntentHeader Header, Uuid ProgramId, Uuid PeriodId,
    TypeIIRangeOperationKind OperationKind, ReservationGrant? PriorGrant, ObservationRange? OldRange,
    ObservationRange NewRange, ImmutableContentRef OpeningOrAmendmentContent, ReservationKey NewReservationKey)
{
    /// <summary>Schema of the content written to the immutable store.</summary>
    public const string Schema = "type-i-i-range-intent.v1";
}
