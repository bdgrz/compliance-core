using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Events;
namespace Badger.Features.AccessControl.Aggregates;

public sealed class TeamRole : Aggregate
{
    readonly Uuid _tenantId;
    readonly Uuid _teamId;
    readonly Uuid _roleId;
    readonly Uuid _selectedCommandId;
    readonly AccessGrantScope _scope;
    DomainEvent? _selectedFact;
    Uuid? _assignmentId;

    public bool IsAssigned => _assignmentId is not null;
    public Uuid? AssignmentId => _assignmentId;
    public Uuid TenantId => _tenantId;
    public Uuid TeamId => _teamId;
    public Uuid RoleId => _roleId;
    public AccessGrantScope Scope => _scope;

    public TeamRole(Uuid tenantId, Uuid teamId, Uuid roleId, Uuid selectedCommandId = default, AccessGrantScope? scope = null)
        : base(RbacIds.TeamRole(tenantId, teamId, roleId, scope),
            new EventStreamAddress(tenantId.ToString(), "rbac-team-roles",
                RbacIds.TeamRole(tenantId, teamId, roleId, scope).ToString()))
    {
        _tenantId = tenantId;
        _teamId = teamId;
        _roleId = roleId;
        _selectedCommandId = selectedCommandId;
        _scope = TeamRoleScopes.Normalize(tenantId, scope);
        On<TeamRoleAssigned>(Apply);
        On<TeamRoleRemoved>(Apply);
    }

    public Result Assign(Uuid commandId, ulong expectedRevision, ActorAttribution actor)
    {
        if (Validate(commandId, actor) is { } error)
            return Result.Failure(error);
        if (_selectedFact is { } prior)
            return prior is TeamRoleAssigned assigned && assigned.ExpectedRevision == expectedRevision &&
                assigned.Actor == actor ? Result.Success : ChangedIntent();
        if (!TeamRoleScopes.IsValid(_tenantId, _scope))
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "A valid organization, program, engagement or shared-resource scope is required."));
        if (_roleId == BuiltInRbac.AdvisorRoleId(_tenantId) || _roleId == BuiltInRbac.AttestRoleId(_tenantId))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden, "Advisor and Attest authority comes only from engagement assignment."));
        if (_roleId == BuiltInRbac.TenantAdministrationRoleId(_tenantId) && _scope.Kind != AccessGrantScopeKind.Organization)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "Org Admin is assigned only at organization scope."));
        if (IsAssigned)
            return Result.Success;
        if (Version != expectedRevision)
            return Conflict("The team role revision changed.");
        RaiseEvent(new TeamRoleAssigned(_tenantId, _teamId, _roleId, commandId, expectedRevision, actor, _scope));
        return Result.Success;
    }

    public Result Remove(Uuid commandId, ulong expectedRevision, Uuid assignmentId, ActorAttribution actor)
    {
        if (Validate(commandId, actor) is { } error)
            return Result.Failure(error);
        if (!TeamRoleScopes.IsValid(_tenantId, _scope))
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "A valid organization, program, engagement or shared-resource scope is required."));
        if (_teamId == BuiltInRbac.AdministratorsTeamId(_tenantId) &&
            _roleId == BuiltInRbac.TenantAdministrationRoleId(_tenantId) && _scope.Kind == AccessGrantScopeKind.Organization)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict, "The Administrators team keeps Org Admin at organization scope."));
        if (_selectedFact is { } prior)
            return prior is TeamRoleRemoved removed && removed.ExpectedRevision == expectedRevision &&
                removed.AssignmentId == assignmentId && removed.Actor == actor ? Result.Success : ChangedIntent();
        if (!_assignmentId.HasValue)
            return Result.Success;
        if (assignmentId == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "An assignment identity is required."));
        if (Version != expectedRevision || _assignmentId != assignmentId)
            return Conflict("The team role revision or assignment episode changed.");
        RaiseEvent(new TeamRoleRemoved(_tenantId, _teamId, _roleId, commandId, expectedRevision, actor, assignmentId, _scope));
        return Result.Success;
    }

    public Result Remove(Uuid commandId, ulong expectedRevision, ActorAttribution actor) =>
        Remove(commandId, expectedRevision, AssignmentId ?? Uuid.Empty, actor);

    RequestError? Validate(Uuid commandId, ActorAttribution actor) =>
        commandId == Uuid.Empty || commandId != _selectedCommandId || actor is null ||
        string.IsNullOrWhiteSpace(actor.Subject) || string.IsNullOrWhiteSpace(actor.Issuer)
            ? new RequestError(RequestErrorKind.Validation, "A selected command identity and original actor are required.")
            : null;

    void Apply(TeamRoleAssigned ev)
    {
        ValidateFact(ev.TenantId, ev.TeamId, ev.RoleId, ev.CommandId, ev.ExpectedRevision, ev.Actor, ev.Scope, ev);

        _assignmentId = ev.CommandId;
    }

    void Apply(TeamRoleRemoved ev)
    {
        ValidateFact(ev.TenantId, ev.TeamId, ev.RoleId, ev.CommandId, ev.ExpectedRevision, ev.Actor, ev.Scope, ev);

        _assignmentId = null;
    }

    void ValidateFact(Uuid tenantId, Uuid teamId, Uuid roleId, Uuid commandId, ulong expectedRevision,
        ActorAttribution actor, AccessGrantScope? scope, DomainEvent fact)
    {
        if (tenantId != _tenantId || teamId != _teamId || roleId != _roleId ||
            TeamRoleScopes.Normalize(tenantId, scope) != _scope || commandId == Uuid.Empty ||
            expectedRevision != Version || actor is null || string.IsNullOrWhiteSpace(actor.Subject) ||
            string.IsNullOrWhiteSpace(actor.Issuer))
            throw new InvalidOperationException("A team role fact must match its owner, actor and original revision.");
        if (commandId != _selectedCommandId)
            return;
        if (_selectedFact is not null)
            throw new InvalidOperationException("One team role operation cannot be accepted more than once.");
        _selectedFact = fact;
    }

    static Result ChangedIntent() => Conflict("This team role command identity already has different accepted intent.");
    static Result Conflict(string message) => Result.Failure(new RequestError(RequestErrorKind.Conflict, message));
}
