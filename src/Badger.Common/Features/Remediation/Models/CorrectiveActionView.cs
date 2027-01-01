using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Remediation.Commands;
using Badger.Features.Work.Commands;
namespace Badger.Features.Remediation.Models;

/// <summary>
///     Owned corrective work for a finding; status is open, completed or cancelled. <paramref name="Revision" /> is the
///     revision of the action's own owner: zero before materialization, one when added, then advanced by each edit
///     and resolution. Change, completion and cancellation commands use this action revision.
/// </summary>
public sealed record CorrectiveActionView(Uuid ActionId, string Description, Uuid OwnerMemberId,
    DateOnly DueOn, string Status, ActorReference AddedBy, DateTimeOffset AddedAt,
    string? ResolutionNotes = null, IReadOnlyList<EvidenceReference>? Evidence = null,
    Uuid? CompletedByMemberId = null, ActorReference? CompletedBy = null,
    DateTimeOffset? CompletedAt = null, long Revision = 0, string? CancellationReason = null,
    Uuid? CancelledByMemberId = null, ActorReference? CancelledBy = null, DateTimeOffset? CancelledAt = null);
