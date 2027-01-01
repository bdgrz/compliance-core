using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Providers.Services;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NamedRecords.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Events;
namespace Badger.Features.Providers.Aggregates;

/// <summary>
///     Owns one provider's content, version and change lifecycle. A governed provider name is unique within the
///     tenant, so every change first holds its name claim on <see cref="ProviderNameClaim" />; this owner then
///     serializes only its own record, never the tenant's other providers.
/// </summary>
public sealed class Provider : NamedRecord
{
    /// <summary>Stream area of the provider owners.</summary>
    public const string Area = "providers";

    /// <summary>The largest serialized provider declaration a change may freeze.</summary>
    public const int MaximumContentBytes = 48 * 1024;

    readonly Uuid _tenantId;

    /// <summary>Opens a provider owner; a non-empty <paramref name="selectedLogicalId" /> selects one logical operation.</summary>
    public Provider(Uuid tenantId, Uuid providerId, Uuid selectedLogicalId = default)
        : base("provider", providerId, new EventStreamAddress(tenantId.ToString(), Area, providerId.ToString()),
            selectedLogicalId)
    {
        _tenantId = tenantId;
        On<ProviderChangeAccepted>(ObserveAccepted);
        On<ProviderChangeCanceled>(ObserveCanceled);
        On<ProviderRecorded>(ObserveProviderApplied);
        On<ProviderRevised>(ObserveProviderApplied);
    }

    /// <inheritdoc />
    public override Result AcceptChange(OperationProvenance operation, bool create, long expectedRevision,
        ImmutableContentRef intent, ImmutableContentRef firstResponse)
    {
        var checkedChange = CheckAccept(operation, create, expectedRevision);
        if (!checkedChange.IsSuccess)
            return checkedChange;
        RaiseEvent(new ProviderChangeAccepted(Stream, create ? 0 : expectedRevision, Generation + 1, intent, null,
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
        if (Revision == 0)
            RaiseEvent(new ProviderRecorded(_tenantId, Id, operation.RootOperationId, content, actor, changedAt,
                operation, intent, null, result));
        else
            RaiseEvent(new ProviderRevised(_tenantId, Id, operation.RootOperationId, Revision + 1, content, actor,
                changedAt, operation, intent, null, result));
        return Result.Success;
    }

    /// <inheritdoc />
    public override Result CancelChange(OperationProvenance operation, ImmutableContentRef failureProof)
    {
        var checkedChange = CheckCancel(operation);
        if (!checkedChange.IsSuccess)
            return checkedChange;
        var pending = PendingForCancel;
        RaiseEvent(new ProviderChangeCanceled(Stream, pending.ExpectedRevision, pending.Generation, pending.Intent,
            failureProof, operation, null, null));
        return Result.Success;
    }

    void ObserveProviderApplied(INamedRecordAppliedFact fact)
        => ObserveApplied(fact);
}
