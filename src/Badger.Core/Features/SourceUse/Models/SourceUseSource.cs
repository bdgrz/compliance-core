using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.SourceUse.Models;

/// <summary>
///     What a pair verified about its proven source acceptance, derived from the immutable workflow intent. A
///     non-null <paramref name="SupersededReason" /> means the source operation is already terminal and the receiver is
///     a no-op. <paramref name="Disposition" /> is the disposition the verified terminal source event kind requires; a
///     settlement carries it, an authorization does not.
/// </summary>
public sealed record SourceUseSource(DurableIntentHeader Header, ImmutableContentRef ParentIntent,
    ReservationKey Key, SourceUseRequirement Requirement, string CommandKind,
    SourceUseSettlementDisposition? Disposition, string? SupersededReason)
{
    /// <summary>A canceled or rejected source requires the process abort and settlement stages to recover any held uses.</summary>
    public bool RequiresAbort { get; init; }
}
