using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Events;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Aggregates;

/// <summary>
///     One team's definition and deletion. Definition is accepted under the team id as its immutable creation
///     identity and deletion under its own command id. An exact retry replays the original acceptance and the same
///     identity with different content conflicts.
/// </summary>
public sealed class Team : Aggregate
{
    readonly Uuid _tenantId;
    bool _isDefined;
    bool _isDeleted;

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The team is already deleted; nothing changes.</summary>
    public static RequestError AlreadyDeleted { get; } = new(RequestErrorKind.Conflict,
        "The team is already deleted.", false);

    public bool IsActive => _isDefined && !_isDeleted;

    public Team(Uuid tenantId, Uuid teamId, Uuid selectedCommandId = default)
        : base(teamId, new EventStreamAddress(tenantId.ToString(), "rbac-teams", teamId.ToString()))
    {
        _tenantId = tenantId;
        Acceptance = new NativeAcceptance(selectedCommandId);
        On<TeamDefined>(ev => AcceptDefinition(ev));
        On<TeamDeleted>(ev => AcceptDeletion(ev));
    }

    /// <summary>Checks a definition against hydrated state without raising anything.</summary>
    public Result PrepareDefine(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "A team requires a name."));
        return _isDefined
            ? Result.Failure(new RequestError(RequestErrorKind.Conflict, "The team is already defined."))
            : Result.Success;
    }

    /// <summary>Accepts the definition as the native fact of <paramref name="operation" />.</summary>
    public Result Define(OperationProvenance operation, ImmutableContentRef firstResponse, string name)
    {
        var prepared = Prepare(operation, firstResponse, PrepareDefine(name));
        if (!prepared.IsSuccess)
            return prepared;
        if (operation.LogicalId != Id)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "Team definition requires its team identity."));
        RaiseEvent(new TeamDefined(_tenantId, Id, name.Trim(), operation.LogicalId, operation, firstResponse));
        return Result.Success;
    }

    /// <summary>
    ///     Checks a deletion against hydrated state without raising anything. A team that is already deleted reports
    ///     <see cref="AlreadyDeleted" />, which dispatchers treat as a terminal no-op.
    /// </summary>
    public Result PrepareDelete()
    {
        if (BuiltInRbac.IsBuiltInTeam(_tenantId, Id))
            return Result.Failure(new RequestError(RequestErrorKind.Conflict, "Built-in teams cannot be deleted."));
        if (!_isDefined)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound, "The team is not defined."));
        return _isDeleted ? Result.Failure(AlreadyDeleted) : Result.Success;
    }

    /// <summary>Accepts the deletion as the native fact of <paramref name="operation" />.</summary>
    public Result Delete(OperationProvenance operation, ImmutableContentRef firstResponse)
    {
        var prepared = Prepare(operation, firstResponse, PrepareDelete());
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new TeamDeleted(_tenantId, Id, operation.LogicalId, operation, firstResponse));
        return Result.Success;
    }

    Result Prepare(OperationProvenance operation, ImmutableContentRef firstResponse, Result prepared)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(firstResponse);
        if (operation.LogicalId == Uuid.Empty || operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A team operation requires its own logical operation."));
        return prepared;
    }

    void Accept(DomainEvent fact, Uuid commandId, OperationProvenance operation)
    {
        OwnerProvenance.RequireOwn(this, commandId, operation);
        Acceptance.Observe(fact);
    }

    void AcceptDefinition(TeamDefined ev)
    {
        RequireIdentity(ev.TenantId, ev.TeamId);
        if (_isDefined)
            throw new InvalidOperationException("A team can only be defined once.");
        Accept(ev, ev.CommandId, ev.Operation);
        _isDefined = true;
    }

    void AcceptDeletion(TeamDeleted ev)
    {
        RequireIdentity(ev.TenantId, ev.TeamId);
        if (BuiltInRbac.IsBuiltInTeam(_tenantId, Id))
            throw new InvalidOperationException("Built-in teams cannot be deleted.");
        if (!_isDefined || _isDeleted)
            throw new InvalidOperationException("Only an active team can be deleted.");
        Accept(ev, ev.CommandId, ev.Operation);
        _isDeleted = true;
    }

    void RequireIdentity(Uuid tenantId, Uuid teamId)
    {
        if (tenantId != _tenantId || teamId != Id)
            throw new InvalidOperationException("A team fact must identify this tenant and team.");
    }
}
