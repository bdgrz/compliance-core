using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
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
using Badger.Features.AccessControl.Commands;
namespace Badger.Features.AccessControl.Models;

/// <summary>The branch the guard chose for one admission and the guard generation its fact will carry.</summary>
public sealed record AdmissionPlan(AdministratorTransitionKind Kind, string? Reason, long Generation)
{
    /// <summary>True when the fact is a withdrawal acceptance.</summary>
    public bool IsWithdrawal => Kind is AdministratorTransitionKind.SuspendMember or
        AdministratorTransitionKind.DeprovisionMember or AdministratorTransitionKind.RemoveAdministratorsAssignment;

    /// <summary>True when the fact is a restoration or registration acceptance.</summary>
    public bool IsRestoration => Kind is AdministratorTransitionKind.ReinstateMember or
        AdministratorTransitionKind.RestoreAdministratorsAssignment or
        AdministratorTransitionKind.RegisterAdministratorsAssignment;
}
