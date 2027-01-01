using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Models;
namespace Badger.Features.Work.Events;

/// <summary>One work item's legacy assignment history was carried into its own stream.</summary>
[Discriminator("bdgrz.work.assignment-history-imported", 1)]
public sealed record WorkItemAssignmentHistoryImported(Uuid TenantId, Uuid ProgramId,
    Uuid WorkItemId, long Revision, Uuid? AssigneeMemberId, bool Escalated,
    IReadOnlyList<WorkAssignmentEntryView> History) : DomainEvent;
