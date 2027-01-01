using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Processes.Models;
namespace Badger.Features.AccessControl.Models;

/// <summary>
///     An operation the guard accepted and has not settled: a withdrawal, a restoration that clears
///     <paramref name="Reason" />, or a first registration of the episode's administrators-team assignment.
/// </summary>
public sealed record PendingTransition(bool IsWithdrawal, Uuid Episode, string? Reason, long Generation,
    bool IsRegistration, bool Superseded = false)
{
    /// <summary>True when the source change lands on the member owner.</summary>
    public bool OwnedByMember => Reason is TenantManagerGuard.Suspended or TenantManagerGuard.Deprovisioned;

    /// <summary>True when the source change lands on the administrators-team assignment owner.</summary>
    public bool OwnedByAssignment => IsRegistration || Reason == TenantManagerGuard.RemovedFromAdministrators;
}
