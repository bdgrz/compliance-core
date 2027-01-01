using Cntryl.Portia;
using Badger.Features.Proofs.Models;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Work.Events;

/// <summary>An existing read-only program ledger prefix was sealed into immutable per-item history before its first native write.</summary>
[Discriminator("bdgrz.work.assignment-history-imported", 2)]
public sealed record WorkAssignmentLegacyHistoryImported(Uuid TenantId, Uuid ProgramId, Uuid WorkItemId,
    Uuid ImportedByCommandId, long Revision, Uuid? AssigneeMemberId, bool Escalated,
    ImmutableContentRef History) : DomainEvent;
