using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Events;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Applications.Aggregates;

/// <summary>Owns one directed application relationship and its local lifecycle revision.</summary>
public sealed class ApplicationRelationship : Aggregate
{
    public const string Area = "application-relationships";

    readonly Uuid _tenantId;
    readonly Uuid _relationshipId;
    ApplicationRelationshipAdded? _added;
    long _revision;
    string? _status;

    public ApplicationRelationship(Uuid tenantId, Uuid relationshipId,
        Uuid selectedLogicalId = default)
        : base(relationshipId, new EventStreamAddress(tenantId.ToString(), Area,
            relationshipId.ToString()))
    {
        _tenantId = tenantId;
        _relationshipId = relationshipId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<ApplicationRelationshipAdded>(Apply);
    }

    public NativeAcceptance Acceptance { get; }
    public long Revision => _revision;
    public string? Status => _status;
    public Uuid? SourceApplicationId => _added?.ApplicationId;
    public Uuid? TargetApplicationId => _added?.TargetApplicationId;
    public string? RelationshipType => _added?.RelationshipType;

    public Result PrepareAdd(long expectedRevision, Uuid sourceApplicationId,
        Uuid targetApplicationId, string relationshipType, Uuid actorMemberId,
        string actorDisplay, DateTimeOffset changedAt)
    {
        if (expectedRevision != 0)
            return Failure(RequestErrorKind.Conflict,
                "A new application relationship expects revision 0.");
        if (_revision != 0)
            return Failure(RequestErrorKind.Conflict,
                "The application relationship already exists.");
        if (_tenantId == Uuid.Empty || sourceApplicationId == Uuid.Empty ||
            targetApplicationId == Uuid.Empty || sourceApplicationId == targetApplicationId ||
            !ApplicationRelationshipIdentity.IsSupported(relationshipType) ||
            _relationshipId != ApplicationRelationshipIdentity.Id(
                sourceApplicationId, relationshipType, targetApplicationId) ||
            actorMemberId == Uuid.Empty || string.IsNullOrWhiteSpace(actorDisplay) ||
            changedAt == default)
            return Failure(RequestErrorKind.Validation,
                "The application relationship identity or author is invalid.");
        return Result.Success;
    }

    public Result Add(OperationProvenance operation, long expectedRevision,
        Uuid sourceApplicationId, Uuid targetApplicationId, string relationshipType,
        Uuid actorMemberId, string actorDisplay, DateTimeOffset changedAt,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(firstResponse);
        ArgumentNullException.ThrowIfNull(operationResult);
        if (operation.Owner != Stream || operation.LogicalId != _relationshipId ||
            operation.CommandKind != nameof(AddApplicationRelationship) ||
            operation.OriginalExpectedRevision != (ulong)expectedRevision)
            return Failure(RequestErrorKind.Validation,
                "The relationship operation must be the exact root creation on its own stream.");
        var prepared = PrepareAdd(expectedRevision, sourceApplicationId, targetApplicationId,
            relationshipType, actorMemberId, actorDisplay, changedAt);
        if (!prepared.IsSuccess)
            return prepared;
        var ev = new ApplicationRelationshipAdded(_tenantId, sourceApplicationId,
            _relationshipId, 1, targetApplicationId, relationshipType, actorMemberId,
            actorDisplay, changedAt)
        {
            Operation = operation,
            FirstResponse = firstResponse,
            OperationResult = operationResult,
            StoredActor = ActorReference.ForMember(actorMemberId, actorDisplay),
        };
        RaiseEvent(ev);
        return Result.Success;
    }

    void Apply(ApplicationRelationshipAdded ev)
    {
        Acceptance.Observe(ev);

        _added = ev;
        _revision = 1;
        _status = ev.RelationshipType == ApplicationRelationshipIdentity.Replaces
            ? "proposed"
            : "active";
    }

    static Result Failure(RequestErrorKind kind, string message) =>
        Result.Failure(new RequestError(kind, message));
}
