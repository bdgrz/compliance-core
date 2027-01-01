using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Models;

/// <summary>One exact attributed change and the source identity it was authorized against; no cumulative history.</summary>
public sealed record WorkAssignmentChangeContent(WorkAssignmentSourceIdentity Source, WorkAssignmentEntryView Entry,
    DateOnly SelectionDate, Cntryl.Portia.Uuid? EffectiveAssigneeMemberId)
{
    public const string Schema = "work-assignment-change.v2";
}
