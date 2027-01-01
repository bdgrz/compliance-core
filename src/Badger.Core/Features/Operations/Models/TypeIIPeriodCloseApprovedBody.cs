using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Operations.Models;

/// <summary>Records the TypeIIPeriodCloseApprovedBody domain fact for one tenant-owned subject revision.</summary>
public sealed record TypeIIPeriodCloseApprovedBody(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    TypeIIPeriodView State,
    DateTimeOffset OccurredAt);
