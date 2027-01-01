using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Rules;
using Badger.Features.TechnologyInventory.Services;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Rules;
using Badger.Features.Versioning.Services;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.TechnologyInventory.Events;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.UserIdentities.Handlers;
namespace Badger.Features.TechnologyInventory.Aggregates;

/// <summary>
///     Owns one manually inventoried data flow and its attributed versions. Every version is the native fact of its
///     own logical operation, so exact retries are decided by the original operation and never by the flow's current
///     content. The carried-asset list is complete and unbounded.
/// </summary>
public sealed class DataFlow : Aggregate
{
    readonly Uuid _tenantId;
    bool _created;
    bool _foreign;
    long _revision;
    DataFlowContent? _content;

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    public bool IsCreated => _created && !_foreign;
    public long Revision => _revision;
    public DataFlowContent? Content => IsCreated ? _content : null;

    public DataFlow(Uuid tenantId, Uuid id, Uuid selectedLogicalId = default)
        : base(id, TechnologyInventoryStreams.Address(tenantId, id))
    {
        _tenantId = tenantId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<DataFlowRevisionRecorded>(ev =>
        {

            Acceptance.Observe(ev);
            _created = true;
            _revision = ev.Revision;
            _content = ev.Content;
        });
        On<TechnologyComponentRevisionRecorded>(_ => _foreign = true);
        On<InformationAssetRevisionRecorded>(_ => _foreign = true);
        On<InformationAssetRecorded>(_ => _foreign = true);
        On<InformationAssetDetailsChanged>(_ => _foreign = true);
        On<InformationAssetClassified>(_ => _foreign = true);
        On<InformationAssetOwnerChanged>(_ => _foreign = true);
        On<InformationAssetRetired>(_ => _foreign = true);
    }

    /// <summary>Checks a creation against hydrated state without raising anything; returns the normalized content.</summary>
    public Result<DataFlowContent> PrepareRecord(DataFlowContent requested)
    {
        var content = TechnologyInventoryRules.Normalize(requested with
        {
            Lifecycle = TechnologyInventoryRules.Active,
        });
        var error = TechnologyInventoryRules.Validate(content);
        if (error is not null)
            return Result<DataFlowContent>.Failure(new RequestError(RequestErrorKind.Validation, error));
        if (_foreign)
            return Result<DataFlowContent>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The identity belongs to another inventory record."));
        return _created
            ? Result<DataFlowContent>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The data flow already exists."))
            : Result<DataFlowContent>.Success(content);
    }

    /// <summary>Accepts the creation as the native fact of <paramref name="operation" />.</summary>
    public Result Record(OperationProvenance operation, ImmutableContentRef firstResponse,
        DataFlowContent requested, ActorReference actor, DateTimeOffset changedAt)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(firstResponse);
        if (operation.LogicalId == Uuid.Empty || operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A data flow creation requires its own logical operation."));
        var prepared = PrepareRecord(requested);
        if (!prepared.IsSuccess)
            return Result.Failure(prepared.Error!);
        RaiseEvent(new DataFlowRevisionRecorded(_tenantId, Id, 1, prepared.Value!, actor, changedAt, operation,
            firstResponse));
        return Result.Success;
    }

    /// <summary>Checks a revision against hydrated state without raising anything; returns the normalized content.</summary>
    public Result<DataFlowContent> PrepareRevise(long expectedRevision,
        Func<DataFlowContent, DataFlowContent> change)
    {
        if (!IsCreated)
            return Failure(CommandFailure.MissingRecord("The data flow was not found."));
        if (expectedRevision != _revision)
            return Failure(CommandFailure.ForVersion(VersionedRecordRules.StaleRevision("data flow", _revision)));
        if (_content!.Lifecycle == TechnologyInventoryRules.Retired)
            return Result<DataFlowContent>.Failure(new RequestError(RequestErrorKind.Conflict,
                "A retired data flow cannot change; record a new identity."));
        var content = TechnologyInventoryRules.Normalize(change(_content!));
        var error = TechnologyInventoryRules.Validate(content) ??
                    (content.EffectiveFrom < _content!.EffectiveFrom
                        ? "A data flow version cannot take effect before its predecessor."
                        : null);
        return error is not null
            ? Failure(CommandFailure.InvalidContent(error))
            : Result<DataFlowContent>.Success(content);
    }

    /// <summary>Accepts the revision as the native fact of <paramref name="operation" />.</summary>
    public Result Revise(OperationProvenance operation, ImmutableContentRef firstResponse, long expectedRevision,
        Func<DataFlowContent, DataFlowContent> change, ActorReference actor, DateTimeOffset changedAt)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(firstResponse);
        if (operation.LogicalId == Uuid.Empty || operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A data flow revision requires its own logical operation."));
        var prepared = PrepareRevise(expectedRevision, change);
        if (!prepared.IsSuccess)
            return Result.Failure(prepared.Error!);
        RaiseEvent(new DataFlowRevisionRecorded(_tenantId, Id, _revision + 1, prepared.Value!, actor, changedAt,
            operation, firstResponse));
        return Result.Success;
    }

    static Result<DataFlowContent> Failure(CommandFailure failure) =>
        Result<DataFlowContent>.Failure(failure.ToRequestError());
}
