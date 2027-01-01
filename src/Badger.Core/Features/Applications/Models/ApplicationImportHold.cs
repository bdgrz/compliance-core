using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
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
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Applications.Events;
namespace Badger.Features.Applications.Models;

/// <summary>
///     What one declared application recorded for one import batch: the exclusive hold, the fence that blocks a
///     delayed operation, the provisional effects of the batch's frozen group and the settlement. A fence may exist
///     without a hold. The record is rebuilt from the application's ordered stream alone.
/// </summary>
public sealed record ApplicationImportHold(Uuid BatchId, ApplicationImportTargetAuthorized? Reserved,
    ApplicationImportEffectCanceled? Fence, IReadOnlyList<ApplicationImportEffectPending> Effects,
    ApplicationImportTargetSettled? Settled)
{
    /// <summary>True while the batch holds the application and has not settled.</summary>
    public bool IsActive => Reserved is not null && Settled is null;

    /// <summary>True when the batch's provisional effects were appended.</summary>
    public bool IsApplied => Effects.Count > 0;
}
