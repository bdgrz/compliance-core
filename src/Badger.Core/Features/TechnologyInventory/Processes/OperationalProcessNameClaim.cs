using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.NamedRecords.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Events;
namespace Badger.Features.TechnologyInventory.Processes;

/// <summary>
///     The authoritative unique reservation of one normalized operational process name within a tenant. Its
///     identity is the typed UUIDv5 of the owner type, the tenant and the normalized name.
/// </summary>
public sealed class OperationalProcessNameClaim : NameClaim
{
    readonly Uuid _tenantId;

    /// <summary>Owner type that seeds the identity.</summary>
    public const string OwnerType = "OperationalProcessNameClaim";

    /// <summary>Stream area of the operational process name claims.</summary>
    public const string Area = "operational-process-name-claims";

    /// <summary>Opens the claim at a known stream.</summary>
    public OperationalProcessNameClaim(Uuid tenantId, EventStreamAddress stream, Uuid selectedLogicalId = default)
        : base(Uuid.Parse(stream.Resource, System.Globalization.CultureInfo.InvariantCulture), stream,
            selectedLogicalId)
    {
        if (stream.Realm != tenantId.ToString() || stream.Area != Area)
            throw new ArgumentException("An operational process name claim lives in its tenant's claim area.", nameof(stream));
        _tenantId = tenantId;
        On<OperationalProcessNameClaimed>(ObserveOperationalProcessNameClaimed);
        On<OperationalProcessNameReleased>(ObserveOperationalProcessNameReleased);
    }

    /// <summary>The claim stream of a normalized name.</summary>
    public static EventStreamAddress AddressOf(Uuid tenantId, string normalizedName) =>
        new(tenantId.ToString(), Area, AggregateIdentity.Create(OwnerType, tenantId, normalizedName).ToString());

    /// <inheritdoc />
    public override Result Claim(OperationProvenance operation, EventStreamAddress holder, long expectedRevision,
        long generation, ImmutableContentRef intent)
    {
        if (!IsOperationalProcessOwner(holder))
            return InvalidHolder();
        var retried = DecideRetry<OperationalProcessNameClaimed>(operation, holder, expectedRevision, generation, intent);
        if (retried is { } decided)
            return decided;
        var checkedClaim = CheckClaim(operation, holder, generation);
        if (!checkedClaim.IsSuccess)
            return checkedClaim;
        RaiseEvent(new OperationalProcessNameClaimed(holder, expectedRevision, generation, intent, null, operation, null, null));
        return Result.Success;
    }

    /// <inheritdoc />
    public override Result Release(OperationProvenance operation, EventStreamAddress holder, long expectedRevision,
        long generation, ImmutableContentRef intent)
    {
        if (!IsOperationalProcessOwner(holder))
            return InvalidHolder();
        var retried = DecideRetry<OperationalProcessNameReleased>(operation, holder, expectedRevision, generation, intent);
        if (retried is { } decided)
            return decided;
        var checkedRelease = CheckRelease(operation, holder, generation);
        if (!checkedRelease.IsSuccess)
            return checkedRelease;
        RaiseEvent(new OperationalProcessNameReleased(holder, expectedRevision, generation, intent, null, operation, null, null));
        return Result.Success;
    }

    void ObserveOperationalProcessNameClaimed(OperationalProcessNameClaimed fact) => ObserveClaimed(fact);

    void ObserveOperationalProcessNameReleased(OperationalProcessNameReleased fact) => ObserveReleased(fact);

    /// <summary>
    ///     Resolves a command whose logical operation this hydration already accepted: an exact retry succeeds without a
    ///     second fact, even after later facts changed who holds the name, and a changed holder, generation, revision,
    ///     intent or binding is a conflict. Null when the command is a new logical operation.
    /// </summary>
    Result? DecideRetry<TFact>(OperationProvenance operation, EventStreamAddress holder, long expectedRevision,
        long generation, ImmutableContentRef intent) where TFact : INamedRecordFact
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.LogicalId == Uuid.Empty || operation.LogicalId != Acceptance.SelectedLogicalId ||
            Acceptance.SelectedFact is null)
            return null;
        var exact = Acceptance.SelectedFact is TFact accepted &&
                    Acceptance.Decide(AcceptedOperationBinding.Of(operation)) == NativeAcceptanceDecision.Replayed &&
                    accepted.Owner == holder && accepted.Revision == expectedRevision &&
                    accepted.Generation == generation && accepted.Intent == intent;
        return exact
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The logical operation was already accepted with different intent.", false));
    }

    bool IsOperationalProcessOwner(EventStreamAddress owner) =>
        owner is not null && owner.Realm == _tenantId.ToString() && owner.Area == InventoryRegisters.Area &&
        !string.IsNullOrWhiteSpace(owner.Resource) &&
        owner.Resource.StartsWith("operational-process-", StringComparison.Ordinal) &&
        Uuid.TryParse(owner.Resource["operational-process-".Length..],
            System.Globalization.CultureInfo.InvariantCulture, out var processId) && processId != Uuid.Empty;

    static Result InvalidHolder() => Result.Failure(new RequestError(RequestErrorKind.Validation,
        "An operational process name claim must belong to a process in its tenant."));
}
