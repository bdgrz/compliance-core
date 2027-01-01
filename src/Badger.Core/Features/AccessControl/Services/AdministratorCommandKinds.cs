using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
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
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
namespace Badger.Features.AccessControl.Services;

/// <summary>Canonical command kinds of the guard-first administrator transitions, and the reason each one withholds.</summary>
static class AdministratorCommandKinds
{
    public const string Suspend = "SuspendMember";
    public const string Deprovision = "DeprovisionMember";
    public const string Reinstate = "ReinstateMember";
    public const string Assign = "AssignTeamMember";
    public const string Remove = "RemoveTeamMember";

    /// <summary>The reason a withdrawing command withholds availability for, or null for other commands.</summary>
    public static string? WithdrawalReason(string commandKind) => commandKind switch
    {
        Suspend => TenantManagerGuard.Suspended,
        Deprovision => TenantManagerGuard.Deprovisioned,
        Remove => TenantManagerGuard.RemovedFromAdministrators,
        _ => null,
    };
}
