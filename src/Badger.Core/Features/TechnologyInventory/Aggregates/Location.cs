using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.TechnologyInventory.Processes;
using Badger.Features.TechnologyInventory.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NamedRecords.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.TechnologyInventory.Events;
namespace Badger.Features.TechnologyInventory.Aggregates;

/// <summary>
///     Owns one location's content, version and change lifecycle. Active names are unique, so every change that needs a
///     name first holds its claim on <see cref="LocationNameClaim" />; this owner then serializes only its own
///     record, never the tenant's other locations.
/// </summary>
public sealed class Location : NamedRecord
{
    readonly Uuid _tenantId;

    /// <summary>Opens a location owner; a non-empty <paramref name="selectedLogicalId" /> selects one logical operation.</summary>
    public Location(Uuid tenantId, Uuid locationId, Uuid selectedLogicalId = default)
        : base("location", locationId, InventoryRegisters.LocationAddress(tenantId, locationId),
            selectedLogicalId)
    {
        _tenantId = tenantId;
        On<LocationChangeAccepted>(ObserveAccepted);
        On<LocationChangeCanceled>(ObserveCanceled);
        On<LocationRevisionRecorded>(ObserveLocationRevision);
    }

    /// <inheritdoc />
    public override Result AcceptChange(OperationProvenance operation, bool create, long expectedRevision,
        ImmutableContentRef intent, ImmutableContentRef firstResponse)
    {
        var checkedChange = CheckAccept(operation, create, expectedRevision);
        if (!checkedChange.IsSuccess)
            return checkedChange;
        RaiseEvent(new LocationChangeAccepted(Stream, create ? 0 : expectedRevision, Generation + 1, intent, null,
            operation, firstResponse, null));
        return Result.Success;
    }

    /// <inheritdoc />
    public override Result ApplyChange(OperationProvenance operation, ImmutableContentRef intent,
        ImmutableContentRef content, ActorReference actor, DateTimeOffset changedAt, ImmutableContentRef result)
    {
        var checkedChange = CheckApply(operation, intent);
        if (!checkedChange.IsSuccess)
            return checkedChange;
        RaiseEvent(new LocationRevisionRecorded(_tenantId, Id, Revision + 1, content, actor, changedAt, operation, intent, null,
            result));
        return Result.Success;
    }

    /// <inheritdoc />
    public override Result CancelChange(OperationProvenance operation, ImmutableContentRef failureProof)
    {
        var checkedChange = CheckCancel(operation);
        if (!checkedChange.IsSuccess)
            return checkedChange;
        var pending = PendingForCancel;
        RaiseEvent(new LocationChangeCanceled(Stream, pending.ExpectedRevision, pending.Generation, pending.Intent,
            failureProof, operation, null, null));
        return Result.Success;
    }

    void ObserveLocationRevision(LocationRevisionRecorded fact) => ObserveApplied(fact);
}
