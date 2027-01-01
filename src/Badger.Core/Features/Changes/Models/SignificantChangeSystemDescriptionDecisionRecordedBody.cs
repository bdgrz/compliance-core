using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Changes.Commands;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Changes.Models;

/// <summary>Records an approved successor or no-change disposition for a significant change's description impact.</summary>
public sealed record SignificantChangeSystemDescriptionDecisionRecordedBody(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    SignificantChangeView State,
    DateTimeOffset OccurredAt);
