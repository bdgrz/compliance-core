using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Applications.Events;
namespace Badger.Features.Applications.Models;

/// <summary>
///     The slot of one batch on its source: the admission fact and the settlement fact once it exists. A settlement
///     with no admission is a fence.
/// </summary>
public sealed record ApplicationImportSourceSlot(Uuid BatchId, ApplicationImportSourceAdmissionRecorded? Admitted,
    ApplicationImportSourceSettled? Settled)
{
    /// <summary>True while the batch holds the source.</summary>
    public bool IsActive => Admitted is not null && Settled is null;

    /// <summary>True when the batch was settled before it was ever admitted.</summary>
    public bool IsFence => Admitted is null && Settled is not null;
}
