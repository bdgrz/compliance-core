using Cntryl.Portia;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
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
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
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
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Services;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
using Badger.Features.Risks.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Aggregates;

/// <summary>
///     The complete nonattest service history of one client and its service epoch. Every recorded service is an
///     immutable fact in record order and advances the epoch by one; no count bounds the history. An admitted preview
///     evaluation is a root fact at the current epoch and leaves the epoch unchanged, so evaluations and later read
///     uses never contend with service records. The owner embeds <see cref="SourceUseReservations" />: a personal
///     decision that holds the exact epoch does not advance it, but a held epoch refuses further services until the
///     use is settled.
/// </summary>
public sealed class ClientServiceIndependence : Aggregate, ISourceUseOwner
{
    /// <summary>Stream area of every client service owner.</summary>
    public const string Area = "client-service-independence";

    /// <summary>The only generation of an evaluation admission.</summary>
    public const long Generation = 1;

    readonly Uuid _tenantId;
    NonattestServiceRecorded? _latest;
    ClientIndependenceEvaluationAdmitted? _selectedAdmission;
    Uuid _lastAdmissionId;
    ulong _epoch;

    /// <summary>Opens the service owner of one client tenant, selecting the logical operation to resolve.</summary>
    public ClientServiceIndependence(Uuid tenantId, Uuid selectedLogicalId = default, Uuid selectedEvaluationId = default)
        : base(AggregateIdentity.Create(nameof(ClientServiceIndependence), tenantId),
            new EventStreamAddress(tenantId.ToString(), Area, tenantId.ToString()))
    {
        _tenantId = tenantId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        SelectedEvaluationId = selectedEvaluationId == Uuid.Empty ? selectedLogicalId : selectedEvaluationId;
        Uses = new SourceUseReservations(Stream);
        On<NonattestServiceRecorded>(recorded => ApplyService(recorded));
        On<ClientIndependenceEvaluationAdmitted>(admitted =>
        {
            Acceptance.Observe(admitted);

            _lastAdmissionId = admitted.Operation.LogicalId;
            if (admitted.Operation.LogicalId == SelectedEvaluationId)
                _selectedAdmission = admitted;
        });
        On<ClientServicePersonalDecisionUseAuthorized>(granted =>
        {
            Acceptance.Observe(granted);

            Uses.ApplyGranted(SourceUsePurpose.EngagementPersonalDecision, granted);
        });
        On<ClientServicePersonalDecisionUseSettled>(settled =>
        {
            Acceptance.Observe(settled);
            Uses.ApplySettled(SourceUsePurpose.EngagementPersonalDecision, settled);
        });
        On<EngagementServiceEpochAuthorized>(granted =>
        {
            Acceptance.Observe(granted);

            Uses.ApplyGranted(SourceUsePurpose.EngagementAcceptance, granted);
        });
        On<EngagementServiceEpochSettled>(settled =>
        {
            Acceptance.Observe(settled);
            Uses.ApplySettled(SourceUsePurpose.EngagementAcceptance, settled);
        });
    }

    /// <summary>The active grants, receiver generation and fences of this owner's source uses.</summary>
    public SourceUseReservations Uses { get; }

    /// <summary>The client tenant this owner serves.</summary>
    public Uuid TenantId => _tenantId;

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The latest recorded service, whose event pins the complete history; null at epoch zero.</summary>
    public NonattestServiceRecorded? LatestService => _latest;

    /// <summary>The service epoch: the number of services ever recorded for this client.</summary>
    public ulong Epoch => _epoch;

    /// <summary>The one evaluation deliberately selected for this hydration.</summary>
    public Uuid SelectedEvaluationId { get; }

    /// <summary>The explicitly selected original evaluation admission.</summary>
    public ClientIndependenceEvaluationAdmitted? AdmissionOf(Uuid evaluationId) =>
        evaluationId == SelectedEvaluationId ? _selectedAdmission : null;

    internal FirmIndependenceReplayCut ReplayCut { get; } = new();
    internal Uuid LastAdmissionId => _lastAdmissionId;

    void ApplyService(NonattestServiceRecorded recorded)
    {
        var operation = recorded.Operation;
        if (recorded.TenantId != _tenantId || operation is null || recorded.OperationId != operation.LogicalId ||
            recorded.ServiceContent is null || recorded.Revision != _epoch + 1 || recorded.FirstResponse is null ||
            recorded.OperationResult is null || Uses.HasActiveUse || operation.LogicalId == _latest?.OperationId ||
            !NativeOwnerHistory.IsOwnRoot(this, operation, nameof(RecordNonattestService), _epoch))
            throw new InvalidOperationException("A service fact must be the next own root of this unheld client service epoch.");

        Acceptance.Observe(recorded);
        _latest = recorded;
        _epoch++;
    }

    /// <summary>Checks the service guards without raising anything.</summary>
    public Result PrepareService(Uuid serviceRecordId, long expectedEpoch)
    {
        if (Acceptance.SelectedLogicalId == serviceRecordId && Acceptance.SelectedFact is not null)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Service identities are immutable and cannot be reused."));
        if (Uses.HasActiveUse)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "A personal decision holds the service epoch of this client; retry after it settles.", true));
        return expectedEpoch == (long)Epoch
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Reload the service epoch of this client before recording another service."));
    }

    /// <summary>Appends one service as the root native fact of its operation and advances the epoch.</summary>
    public Result RecordService(OperationProvenance operation, ImmutableContentRef serviceContent,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(serviceContent);
        ArgumentNullException.ThrowIfNull(firstResponse);
        ArgumentNullException.ThrowIfNull(operationResult);
        if (_tenantId == Uuid.Empty || operation.OriginalExpectedRevision is not { } expected ||
            string.IsNullOrEmpty(operation.AuthoredIntentSha256) ||
            !NativeOwnerHistory.IsOwnRoot(this, operation, nameof(RecordNonattestService), expected))
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A service is the logical operation of its own record on its client's owner."));
        var prepared = PrepareService(operation.LogicalId, (long)expected);
        if (!prepared.IsSuccess)
            return prepared;
        var cut = ReplayCut.Require(this, Acceptance, operation);
        if (!cut.IsSuccess)
            return cut;
        RaiseEvent(new NonattestServiceRecorded(_tenantId, operation.LogicalId, serviceContent, operation, Epoch + 1,
            firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Checks the evaluation admission guards without raising anything.</summary>
    public Result PrepareEvaluation(Uuid evaluationId, long expectedEpoch)
    {
        if (Acceptance.SelectedLogicalId == evaluationId && Acceptance.SelectedFact is not null)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Evaluation identities are immutable and cannot be reused."));
        return expectedEpoch == (long)Epoch
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Reload the service epoch of this client before evaluating it."));
    }

    /// <summary>
    ///     Admits the evaluation as the root native fact of its operation. The frozen intent must have captured exactly
    ///     the epoch this owner holds, otherwise a service was recorded while the intent was prepared.
    /// </summary>
    public Result AdmitEvaluation(OperationProvenance operation, ImmutableContentRef intent, ulong intentEpoch,
        ImmutableContentRef firstResponse)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(firstResponse);
        if (_tenantId == Uuid.Empty || operation.OriginalExpectedRevision is not { } expected ||
            string.IsNullOrEmpty(operation.AuthoredIntentSha256) ||
            !NativeOwnerHistory.IsOwnRoot(this, operation, nameof(EvaluateClientIndependence), expected))
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "An evaluation is the logical operation of its own preview on its client's owner."));
        var prepared = PrepareEvaluation(operation.LogicalId, (long)expected);
        if (!prepared.IsSuccess)
            return prepared;
        if (intentEpoch != Epoch)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "A service was recorded while the evaluation was prepared; reload and retry.", true));
        var cut = ReplayCut.Require(this, Acceptance, operation);
        if (!cut.IsSuccess)
            return cut;
        RaiseEvent(new ClientIndependenceEvaluationAdmitted(Stream, (long)Epoch, Generation, intent, null, operation,
            firstResponse, null));
        return Result.Success;
    }

    /// <summary>Holds the exact complete service history for a personal decision; the epoch does not advance.</summary>
    public Result AuthorizePersonalDecisionUse(OperationProvenance operation, ImmutableContentRef intent,
        long generation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A service history is held on its own client stream."));
        Uses.RequireForAppend(SourceUsePurpose.EngagementPersonalDecision, operation, generation, Version, CommittedStreamPosition);
        var cut = ReplayCut.Require(this, Acceptance, operation);
        if (!cut.IsSuccess)
            return cut;
        RaiseEvent(new ClientServicePersonalDecisionUseAuthorized(Stream, (long)Epoch, generation, intent, null,
            operation, null, null));
        return Result.Success;
    }

    /// <summary>Settles a personal decision use, or fences its key when no grant exists yet.</summary>
    public Result SettlePersonalDecisionUse(OperationProvenance operation, ImmutableContentRef intent, long generation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A settlement is recorded on the held client stream."));
        Uses.RequireForAppend(SourceUsePurpose.EngagementPersonalDecision, operation, generation, Version, CommittedStreamPosition);
        var cut = ReplayCut.Require(this, Acceptance, operation);
        if (!cut.IsSuccess)
            return cut;
        RaiseEvent(new ClientServicePersonalDecisionUseSettled(Stream, (long)Epoch, generation, intent, null,
            operation, null, null));
        return Result.Success;
    }

    /// <summary>Holds the exact complete service history for an acceptance or staff assignment; the epoch does not advance.</summary>
    public Result AuthorizeEngagementEpoch(OperationProvenance operation, ImmutableContentRef intent, long generation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A service history is held on its own client stream."));
        Uses.RequireForAppend(SourceUsePurpose.EngagementAcceptance, operation, generation, Version, CommittedStreamPosition);
        var cut = ReplayCut.Require(this, Acceptance, operation);
        if (!cut.IsSuccess)
            return cut;
        RaiseEvent(new EngagementServiceEpochAuthorized(Stream, (long)Epoch, generation, intent, null, operation,
            null, null));
        return Result.Success;
    }

    /// <summary>Settles an engagement epoch hold, or fences its key when no grant exists yet.</summary>
    public Result SettleEngagementEpoch(OperationProvenance operation, ImmutableContentRef intent, long generation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A settlement is recorded on the held client stream."));
        Uses.RequireForAppend(SourceUsePurpose.EngagementAcceptance, operation, generation, Version, CommittedStreamPosition);
        var cut = ReplayCut.Require(this, Acceptance, operation);
        if (!cut.IsSuccess)
            return cut;
        RaiseEvent(new EngagementServiceEpochSettled(Stream, (long)Epoch, generation, intent, null, operation, null,
            null));
        return Result.Success;
    }
    protected override void Apply(DomainEvent ev)
    {
        if (!ev.Metadata.IsAudit)
            ReplayCut.Observe(ev);
        base.Apply(ev);
        Uses.ObserveOwnerFact(ev);
    }
}
