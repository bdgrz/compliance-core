using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Projections;
namespace Badger.Features.Applications.Aggregates;

public sealed partial class DeclaredApplication
{
    const string ActiveRelationshipState = "active";
    const string RemovedRelationshipState = "removed";

    readonly Dictionary<Uuid, ApplicationRelationshipState> _relationships = [];
    long _relationshipRevision;

    internal long SourceRelationshipRevision => _relationshipRevision;

    public IReadOnlyList<ApplicationRelationshipView> ReadApplicationRelationships() =>
        _relationships.Values.Where(static relationship => relationship.IsActive)
            .Select(static relationship => relationship.View)
            .OrderBy(static relationship => relationship.RelationshipId.ToString(),
                StringComparer.Ordinal)
            .ToArray();

    internal IReadOnlyList<ApplicationRelationshipHistoryEntry>
        ReadApplicationRelationshipHistory() => _relationships.Values
        .Select(static relationship => new ApplicationRelationshipHistoryEntry(
            relationship.View, relationship.IsActive, relationship.EventCount))
        .OrderBy(static relationship => relationship.View.RelationshipId.ToString(),
            StringComparer.Ordinal)
        .ToArray();

    internal IEnumerable<ApplicationRelationshipHistoryEntry>
        EnumerateApplicationRelationshipHistory() => _relationships.Values
        .Select(static relationship => new ApplicationRelationshipHistoryEntry(
            relationship.View, relationship.IsActive, relationship.EventCount));

    public bool TryGetApplicationRelationship(Uuid relationshipId,
        out ApplicationRelationshipView? relationship, out bool isActive)
    {
        if (_relationships.TryGetValue(relationshipId, out var state))
        {
            relationship = state.View;
            isActive = state.IsActive;
            return true;
        }
        relationship = null;
        isActive = false;
        return false;
    }

    public bool TryResolveApplicationRelationshipAdd(Uuid relationshipId,
        Uuid targetApplicationId, string relationshipType,
        out Result<ApplicationRelationshipChange> result)
    {
        if (!_relationships.TryGetValue(relationshipId, out var state))
        {
            result = default;
            return false;
        }
        result = state.View.TargetApplicationId == targetApplicationId &&
                 state.View.RelationshipType == relationshipType
            ? Result<ApplicationRelationshipChange>.Success(Change(state))
            : Conflict("A relationship ID cannot be reused with different content.");
        return true;
    }

    public bool TryResolveApplicationRelationshipRemoval(Uuid relationshipId,
        out Result<ApplicationRelationshipChange> result)
    {
        if (!_relationships.TryGetValue(relationshipId, out var state) || state.IsActive)
        {
            result = default;
            return false;
        }
        result = Result<ApplicationRelationshipChange>.Success(Change(state));
        return true;
    }

    public Result<ApplicationRelationshipChange> AddApplicationRelationship(
        long expectedRelationshipRevision, Uuid relationshipId, Uuid targetApplicationId,
        string relationshipType, Uuid actorMemberId, string actorDisplay,
        DateTimeOffset changedAt)
    {
        if (relationshipId == Uuid.Empty || targetApplicationId == Uuid.Empty ||
            Id == Uuid.Empty || targetApplicationId == Id ||
            relationshipType is not "depends_on" and not "replaces")
            return Invalid("A relationship requires nonempty distinct IDs and a supported type.");
        if (relationshipId != ApplicationRelationshipIdentity.Id(Id, relationshipType,
                targetApplicationId))
            return Invalid("A relationship ID must match its directed source, type and target tuple.");
        if (expectedRelationshipRevision < 0)
            return Invalid("The expected relationship revision cannot be negative.");
        if (TryResolveApplicationRelationshipAdd(relationshipId, targetApplicationId,
                relationshipType, out var retry))
            return retry;
        if (!_created)
            return Missing("The application was not found.");
        if (_retired)
            return Conflict("Relationships cannot be changed on a retired application.");
        if (expectedRelationshipRevision != _relationshipRevision)
            return Result<ApplicationRelationshipChange>.Failure(
                ApplicationRelationshipConcurrency.SourceChanged());
        if (_relationships.Values.Any(relationship => relationship.IsActive &&
            relationship.View.TargetApplicationId == targetApplicationId &&
            relationship.View.RelationshipType == relationshipType))
            return Conflict("An active relationship of this type already exists for the target.");

        var nextRevision = _relationshipRevision + 1;
        RaiseEvent(new ApplicationRelationshipAdded(_tenantId, Id, relationshipId,
            nextRevision, targetApplicationId, relationshipType, actorMemberId,
            actorDisplay, changedAt)
        {
            StoredActor = ActorReference.ForMember(actorMemberId, actorDisplay),
        });
        return Result<ApplicationRelationshipChange>.Success(new ApplicationRelationshipChange(
            relationshipId, nextRevision, ActiveRelationshipState));
    }

    public Result<ApplicationRelationshipChange> RemoveApplicationRelationship(
        long expectedRelationshipRevision, Uuid relationshipId, Uuid actorMemberId,
        string actorDisplay, DateTimeOffset changedAt)
    {
        if (relationshipId == Uuid.Empty)
            return Invalid("A relationship ID cannot be empty.");
        if (!_relationships.TryGetValue(relationshipId, out var state))
            return Missing("The application relationship was not found.");
        if (!state.IsActive)
            return Result<ApplicationRelationshipChange>.Success(Change(state));
        if (!_created)
            return Missing("The application was not found.");
        if (_retired)
            return Conflict("Relationships cannot be changed on a retired application.");
        if (expectedRelationshipRevision < 0)
            return Invalid("The expected relationship revision cannot be negative.");
        if (expectedRelationshipRevision != _relationshipRevision)
            return Result<ApplicationRelationshipChange>.Failure(
                ApplicationRelationshipConcurrency.SourceChanged());

        var nextRevision = _relationshipRevision + 1;
        RaiseEvent(new ApplicationRelationshipRemoved(_tenantId, Id, relationshipId,
            nextRevision, state.View.TargetApplicationId, state.View.RelationshipType,
            actorMemberId, actorDisplay, changedAt)
        {
            StoredActor = ActorReference.ForMember(actorMemberId, actorDisplay),
        });
        return Result<ApplicationRelationshipChange>.Success(new ApplicationRelationshipChange(
            relationshipId, nextRevision, RemovedRelationshipState));
    }

    void RegisterApplicationRelationshipEvents()
    {
        On<ApplicationRelationshipAdded>(ev =>
        {

            _relationshipRevision = ev.RelationshipRevision;
            _relationships.Add(ev.RelationshipId, new ApplicationRelationshipState(
                new ApplicationRelationshipView(ev.RelationshipId, ev.TargetApplicationId,
                    ev.RelationshipType, ev.ActorMemberId, ev.ActorDisplay, ev.ChangedAt)
                {
                    TenantId = ev.TenantId,
                    SourceApplicationId = Id,
                    Revision = ev.RelationshipRevision,
                    Status = ActiveRelationshipState,
                    ChangedBy = ev.Actor,
                }, true,
                ev.RelationshipRevision, 1));
        });
        On<ApplicationRelationshipRemoved>(ev =>
        {
            var state = _relationships[ev.RelationshipId];
            _relationshipRevision = ev.RelationshipRevision;
            _relationships[ev.RelationshipId] = state with
            {
                View = state.View with
                {
                    Revision = ev.RelationshipRevision,
                    Status = RemovedRelationshipState,
                    ChangedBy = ev.Actor,
                    ChangedAt = ev.ChangedAt,
                    RemovalReason = ev.Reason,
                    Approval = null,
                },
                IsActive = false,
                RelationshipRevision = ev.RelationshipRevision,
                EventCount = state.EventCount + 1,
            };
        });
    }

    static ApplicationRelationshipChange Change(ApplicationRelationshipState state) =>
        new(state.View.RelationshipId, state.RelationshipRevision,
            state.IsActive ? ActiveRelationshipState : RemovedRelationshipState);

    static Result<ApplicationRelationshipChange> Invalid(string message) =>
        Result<ApplicationRelationshipChange>.Failure(new RequestError(RequestErrorKind.Validation,
            message));

    static Result<ApplicationRelationshipChange> Missing(string message) =>
        Result<ApplicationRelationshipChange>.Failure(new RequestError(RequestErrorKind.NotFound,
            message));

    static Result<ApplicationRelationshipChange> Conflict(string message) =>
        Result<ApplicationRelationshipChange>.Failure(new RequestError(RequestErrorKind.Conflict,
            message));

    sealed record ApplicationRelationshipState(ApplicationRelationshipView View,
        bool IsActive, long RelationshipRevision, long EventCount);
}

sealed record ApplicationRelationshipHistoryEntry(
    ApplicationRelationshipView View, bool IsActive, long EventCount);
