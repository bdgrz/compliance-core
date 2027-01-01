using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Models;

/// <summary>Recorded accountability for one work item: revision, assignee, escalation, and history.</summary>
public sealed record WorkAssignmentState(long Revision, Uuid? AssigneeMemberId, bool Escalated,
    IReadOnlyList<WorkAssignmentEntryView> History)
{
    public static WorkAssignmentState Empty { get; } = new(0, null, false, []);
}
