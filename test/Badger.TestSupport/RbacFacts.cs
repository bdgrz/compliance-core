using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests;

/// <summary>Builds well-formed native role and team facts and drives the owners with fresh logical operations.</summary>
static class RbacFacts
{
    static readonly ActorReference Actor = ActorReference.ForSystemProcess("system", "system");
    static readonly DateTimeOffset At = new(2026, 10, 23, 12, 0, 0, TimeSpan.Zero);

    /// <summary>The provenance of an operation on <paramref name="owner" />.</summary>
    public static OperationProvenance Provenance(Aggregate owner, string commandKind, Uuid commandId,
        ActorReference? actor = null) =>
        OwnerProvenance.For(owner, commandId, commandKind, actor ?? Actor, "current", null, new string('a', 64), At);

    public static RoleDefined RoleDefinedFact(Uuid tenantId, Uuid roleId, string name)
    {
        var operation = Provenance(new Role(tenantId, roleId), "DefineRole", roleId);
        return new RoleDefined(tenantId, roleId, name, roleId, operation, TenantFacts.Response());
    }

    public static RoleRenamed RoleRenamedFact(Uuid tenantId, Uuid roleId, string name)
    {
        var operation = Provenance(new Role(tenantId, roleId), "RenameRole", Uuid.CreateVersion4());
        return new RoleRenamed(tenantId, roleId, name, operation.LogicalId, operation, TenantFacts.Response());
    }

    public static RoleDeleted RoleDeletedFact(Uuid tenantId, Uuid roleId)
    {
        var operation = Provenance(new Role(tenantId, roleId), "DeleteRole", Uuid.CreateVersion4());
        return new RoleDeleted(tenantId, roleId, operation.LogicalId, operation, TenantFacts.Response());
    }

    public static TeamDefined TeamDefinedFact(Uuid tenantId, Uuid teamId, string name)
    {
        var operation = Provenance(new Team(tenantId, teamId), "DefineTeam", teamId);
        return new TeamDefined(tenantId, teamId, name, teamId, operation, TenantFacts.Response());
    }

    public static TeamDeleted TeamDeletedFact(Uuid tenantId, Uuid teamId)
    {
        var operation = Provenance(new Team(tenantId, teamId), "DeleteTeam", Uuid.CreateVersion4());
        return new TeamDeleted(tenantId, teamId, operation.LogicalId, operation, TenantFacts.Response());
    }

    /// <summary>Defines the role under its own id, the creation identity the handler uses.</summary>
    public static Result Define(this Role role, string name) =>
        role.Define(Provenance(role, "DefineRole", role.Id), TenantFacts.Response(), name);

    public static Result Rename(this Role role, string name) =>
        role.Rename(Provenance(role, "RenameRole", Uuid.CreateVersion4()), TenantFacts.Response(), name);

    public static Result Delete(this Role role) =>
        role.Delete(Provenance(role, "DeleteRole", Uuid.CreateVersion4()), TenantFacts.Response());

    /// <summary>Defines the team under its own id, the creation identity the handler uses.</summary>
    public static Result Define(this Team team, string name) =>
        team.Define(Provenance(team, "DefineTeam", team.Id), TenantFacts.Response(), name);

    public static Result Delete(this Team team) =>
        team.Delete(Provenance(team, "DeleteTeam", Uuid.CreateVersion4()), TenantFacts.Response());
}
