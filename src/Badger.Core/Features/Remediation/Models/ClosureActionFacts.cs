using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Remediation.Models;

/// <summary>
///     What a closure reads from one action: its owner and its terminal completion or cancellation, with the
///     evidence manifest for completed work or the reason for cancelled work. The closer and exact waiver proof
///     remain separate. These are the required
///     facts of the closure use and are verified content. <paramref name="Refusal" /> is the permanent reason the action
///     cannot be held for this closure, or null.
/// </summary>
public sealed record ClosureActionFacts(Uuid ActionId, Uuid OwnerMemberId, bool Completed, Uuid? CompletedByMemberId,
    NativeFactReference? CompletionFact, ImmutableContentRef? EvidenceManifest, Uuid CloserMemberId, bool WaiverProven,
    string? Refusal, bool Cancelled = false, NativeFactReference? CancellationFact = null,
    string? CancellationReason = null, Uuid? CancelledByMemberId = null);
