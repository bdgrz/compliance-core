using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.History;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Rules;
using Badger.Features.Versioning.Services;
using Badger.Features.Exports.Commands;
using Badger.Features.Programs.Events;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Programs.Aggregates;

/// <summary>Current service authority and selected native receipt; authored values and history compose explicitly.</summary>
public sealed class ClientService : Aggregate
{
    public const string Area = "client-services";
    readonly Uuid _tenantId;
    bool _created;
    bool _retired;
    long _revision;
    Uuid _programId;
    ulong _sequence;
    IProductClientServiceFact? _value;
    ClientServiceRetired? _retirement;

    public ClientService(Uuid tenantId, Uuid serviceId, Uuid selectedLogicalId = default)
        : base(serviceId, new EventStreamAddress(tenantId.ToString(), Area, serviceId.ToString()))
    {
        _tenantId = tenantId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<ClientServiceCreated>(ApplyFact);
        On<ClientServiceRevised>(ApplyFact);
        On<ClientServiceRetired>(ApplyFact);
    }

    public Uuid TenantId => _tenantId;
    public bool IsCreated => _created;
    public bool IsActive => _created && !_retired;
    public long Revision => _revision;
    public Uuid? ProgramId => _programId == Uuid.Empty ? null : _programId;
    public ulong NativeSequence => _sequence;
    public ImmutableContentRef? CurrentContent => _value?.Content;
    public IProductClientServiceFact? CurrentValueFact => _value;
    public ClientServiceRetired? Retirement => _retirement;
    public NativeAcceptance Acceptance { get; }
    bool _emitting;
    internal NativeReplayCommitment NativeCut { get; } = new();

    public Result PrepareCreate() => !_created ? Result.Success : Failure(RequestErrorKind.Conflict,
        "The service already exists with different content.");

    public Result PrepareChange(long expectedRevision)
    {
        if (!_created)
            return Failure(RequestErrorKind.NotFound, "The service was not found.");
        if (_retired)
            return Failure(RequestErrorKind.Conflict, "The service is retired.");
        return expectedRevision == Revision ? Result.Success :
            Result.Failure(CommandFailure.ForVersion(VersionedRecordRules.StaleRevision("service", Revision)).ToRequestError());
    }

    public Result Create(OperationProvenance operation, Uuid programId, ImmutableContentRef content,
        ImmutableContentRef first, ImmutableContentRef result)
    {
        var cut = NativeCut.Require(this, Acceptance, operation);
        if (!cut.IsSuccess)
            return cut;
        var ready = PrepareCreate();
        if (!ready.IsSuccess)
            return ready;
        if (programId == Uuid.Empty)
            return Failure(RequestErrorKind.Validation, "A service requires its owning program.");
        return Append(new ClientServiceCreated(_tenantId, Id, programId, 1, content, operation.AcceptedAt,
            operation, first, result, NativeSequence + 1));
    }

    public Result Revise(OperationProvenance operation, ImmutableContentRef content,
        ImmutableContentRef first, ImmutableContentRef result)
    {
        var ready = PrepareAppend(operation);
        if (!ready.IsSuccess)
            return ready;
        return Append(new ClientServiceRevised(_tenantId, Id, _programId, Revision + 1, content, operation.AcceptedAt,
            operation, first, result, NativeSequence + 1));
    }

    public Result Retire(OperationProvenance operation, ImmutableContentRef retirement,
        ImmutableContentRef first, ImmutableContentRef result)
    {
        var ready = PrepareAppend(operation);
        if (!ready.IsSuccess)
            return ready;
        return Append(new ClientServiceRetired(_tenantId, Id, _programId, Revision + 1, _value!.Content, retirement,
            operation.AcceptedAt, operation, first, result, NativeSequence + 1));
    }

    Result PrepareAppend(OperationProvenance operation)
    {
        var cut = NativeCut.Require(this, Acceptance, operation);
        if (!cut.IsSuccess)
            return cut;
        return operation.OriginalExpectedRevision is { } expected && expected <= long.MaxValue
            ? PrepareChange((long)expected) : Failure(RequestErrorKind.Conflict, "A service change requires its original business revision.");
    }

    internal void ObserveVerified(DomainEvent ev)
    {
        ApplyFact((IProductClientServiceFact)ev);
        NativeCut.Observe(ev, false);
    }

    protected override void Apply(DomainEvent ev)
    {
        base.Apply(ev);
        if (!ev.Metadata.IsAudit)
            NativeCut.Observe(ev, _emitting);
    }

    Result Append<TFact>(TFact fact) where TFact : DomainEvent, IProductClientServiceFact
    {
        if (!ProductClientServiceHistory.HasValidHeader(fact))
            return Failure(RequestErrorKind.Validation,
                "A service change requires its exact native root, member and immutable references.");
        _emitting = true;
        try
        {
            RaiseEvent(fact);
        }
        finally
        {
            _emitting = false;
        }
        return Result.Success;
    }

    void ApplyFact(IProductClientServiceFact fact)
    {
        switch (fact)
        {
            case ClientServiceCreated:
                _created = true;
                _programId = fact.ProgramId;
                _value = fact;
                break;
            case ClientServiceRevised:
                _value = fact;
                break;
            case ClientServiceRetired retired:
                _retired = true;
                _retirement = retired;
                break;
        }
        Acceptance.Observe((DomainEvent)fact);
        _revision = fact.Revision;
        _sequence = fact.NativeSequence;
    }

    static Result Failure(RequestErrorKind kind, string message) => Result.Failure(new RequestError(kind, message));
}
