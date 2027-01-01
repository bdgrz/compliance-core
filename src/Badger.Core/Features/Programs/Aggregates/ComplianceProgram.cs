using System.Globalization;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditPackages.Rules;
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
using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Events;
using Badger.Features.Programs.History;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Rules;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Rules;
using Badger.Features.Versioning.Services;
using Badger.Features.Work.Models;
using Cntryl.Portia;
namespace Badger.Features.Programs.Aggregates;

/// <summary>Current program authority and one selected native acceptance; all criteria history composes outside it.</summary>
public sealed class ComplianceProgram : Aggregate
{
    public const string Area = "programs";
    readonly Uuid _tenantId;
    bool _created;
    long _revision;
    bool _lastChangeWasSelection;
    ProgramCriteriaEditionSelected? _selection;
    CriteriaPublicationProof? _initialPublication;
    DateTimeOffset _initialSelectionChangedAt;
    ImmutableContentRef? _content;
    ulong _nativeSequence;
    ulong _creationGeneration;
    string _stage = "readiness";
    string? _fencedCreationIntent;
    ActorReference? _fencedCreationActor;

    public ComplianceProgram(Uuid tenantId, Uuid programId, Uuid selectedLogicalId = default)
        : base(programId, new EventStreamAddress(tenantId.ToString(), Area, programId.ToString()))
    {
        _tenantId = tenantId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<ProgramCreated>(ApplyFact);
        On<ProgramRenamed>(ApplyFact);
        On<ProgramTargetsRevised>(ApplyFact);
        On<ProgramStageChanged>(ApplyFact);
        On<ProgramRevised>(ApplyFact);
        On<ProgramCriteriaEditionSelected>(ApplyFact);
        On<ProgramCreationAttemptFenced>(ApplyCreationFence);
    }

    public Uuid TenantId => _tenantId;
    public bool IsCreated => _created;
    public long Revision => _revision;
    public Uuid? CriteriaEditionId => _selection?.EditionId ?? _initialPublication?.EditionId;
    public string Stage => _stage;
    public CriteriaPublicationProof? InitialCriteriaPublication => _initialPublication;
    public ProgramCriteriaEditionSelected? CurrentSelection => _selection;
    public ImmutableContentRef? CurrentContent => _content;
    public ulong NativeSequence => _nativeSequence;
    public ulong CreationGeneration => _creationGeneration;
    internal string? FencedCreationIntent => _fencedCreationIntent;
    internal ActorReference? FencedCreationActor => _fencedCreationActor;
    public bool LastChangeWasSelection => _lastChangeWasSelection;
    public NativeAcceptance Acceptance { get; }
    bool _emitting;
    internal NativeReplayCommitment NativeCut { get; } = new();

    public Result PrepareCreate() => !_created ? Result.Success : Failure("The program already exists with different content.");

    public Result PrepareCreate(ulong generation, OperationProvenance operation)
    {
        var ready = PrepareCreate();
        if (!ready.IsSuccess)
            return ready;
        if (generation != _creationGeneration)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The creation attempt was fenced; reauthorize before retrying.", true));
        return MatchesFence(operation) ? Result.Success : Failure("The program identity is bound to different creation intent.");
    }

    /// <summary>Competes at the observed physical position with an earlier unknown creation append.</summary>
    public Result FenceCreationAttempt(ulong expectedPosition, ulong generation, OperationProvenance operation,
        AccessAdmissionEvidence admission)
    {
        var guard = NativeCut.Require(this, Acceptance, operation);
        if (!guard.IsSuccess)
            return guard;
        if (_created)
            return Failure("The program has already been created.");
        if (generation != _creationGeneration || expectedPosition != CommittedStreamPosition)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The creation source changed before the fence; reconcile and reauthorize.", true));
        if (!MatchesFence(operation) || !ProgramAdmissionEvidence.MatchesNew(admission, _tenantId, Id, Stream, operation, checked(generation + 1)))
            return Failure("The recovery intent or admission does not match this program identity.");
        Emit(new ProgramCreationAttemptFenced(_tenantId, Id, checked(generation + 1), expectedPosition, operation, admission));
        return Result.Success;
    }

    public Result PrepareRevise(long expectedRevision) => !_created
        ? Result.Failure(new RequestError(RequestErrorKind.NotFound, "The program was not found."))
        : expectedRevision != Revision ? Stale() : Result.Success;

    public Result<bool> PrepareSelection(long expectedRevision, Uuid editionId)
    {
        if (!_created)
            return Result<bool>.Failure(new RequestError(RequestErrorKind.NotFound, "The program was not found."));
        if (editionId == Uuid.Empty)
            return Result<bool>.Failure(new RequestError(RequestErrorKind.Validation, "A criteria edition is required."));
        if (CriteriaEditionId == editionId && (expectedRevision == Revision || _lastChangeWasSelection && expectedRevision + 1 == Revision))
            return Result<bool>.Success(false);
        return expectedRevision != Revision ? Result<bool>.Failure(Stale().Error!) : Result<bool>.Success(true);
    }

    public Result Create(OperationProvenance operation, ImmutableContentRef content, ImmutableContentRef first,
        ImmutableContentRef result, CriteriaPublicationProof publication, AccessAdmissionEvidence admission, ulong generation)
    {
        var guard = NativeCut.Require(this, Acceptance, operation);
        if (!guard.IsSuccess)
            return guard;
        var prepared = PrepareCreate(generation, operation);
        if (!prepared.IsSuccess)
            return prepared;
        if (generation == 0 || !ValidPublication(publication))
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "An exact published criteria edition is required."));
        if (!ProgramAdmissionEvidence.MatchesNew(admission, _tenantId, Id, Stream, operation, generation))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden, "A source-authoritative program admission is required."));
        Emit(new ProgramCreated(_tenantId, Id, 1, content, operation.AcceptedAt, operation, first, result, NativeSequence + 1, 1)
        {
            CriteriaEditionId = publication.EditionId,
            CriteriaPublication = publication,
            AccessAdmission = admission,
            CreationGeneration = generation,
        });
        return Result.Success;
    }

    public Result Revise(OperationProvenance operation, ImmutableContentRef content, ImmutableContentRef first,
        ImmutableContentRef result)
    {
        var guard = NativeCut.Require(this, Acceptance, operation);
        if (!guard.IsSuccess)
            return guard;
        if (operation.OriginalExpectedRevision is not { } expected || expected > long.MaxValue)
            return Failure("A program revision requires its original business revision.");
        var prepared = PrepareRevise((long)expected);
        if (!prepared.IsSuccess)
            return prepared;
        Emit(new ProgramRevised(_tenantId, Id, Revision + 1, content, operation.AcceptedAt, operation, first, result, NativeSequence + 1, 1));
        return Result.Success;
    }

    public Result SelectCriteriaEdition(OperationProvenance operation, Uuid editionId, ImmutableContentRef first,
        ImmutableContentRef result, CriteriaPublicationProof publication, AccessAdmissionEvidence admission)
    {
        var guard = NativeCut.Require(this, Acceptance, operation);
        if (!guard.IsSuccess)
            return guard;
        if (operation.OriginalExpectedRevision is not { } expected || expected > long.MaxValue)
            return Failure("A criteria selection requires its original business revision.");
        var prepared = PrepareSelection((long)expected, editionId);
        if (!prepared.IsSuccess)
            return Result.Failure(prepared.Error!);
        if (!ValidPublication(publication) || publication.EditionId != editionId)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "An exact published criteria edition is required."));
        if (!ProgramAdmissionEvidence.MatchesNew(admission, _tenantId, operation.LogicalId, Stream, operation))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden, "A source-authoritative program admission is required."));
        var changed = prepared.Value;
        Emit(new ProgramCriteriaEditionSelected(_tenantId, Id, Revision + (changed ? 1 : 0), editionId, _content!,
            changed ? operation.AcceptedAt : (_selection?.ChangedAt ?? _initialSelectionChangedAt), operation, first, result, NativeSequence + 1, changed ? 1 : 0)
        {
            CriteriaPublication = publication,
            AccessAdmission = admission,
        });
        return Result.Success;
    }

    public Result Rename(OperationProvenance operation, string previousName, string name,
        ImmutableContentRef content, ImmutableContentRef first, ImmutableContentRef result)
    {
        var prepared = PrepareNamed(operation);
        if (!prepared.IsSuccess)
            return prepared;
        var changed = previousName != name;
        Emit(new ProgramRenamed(_tenantId, Id, Revision + (changed ? 1 : 0), previousName, name,
            _content!, content, operation.AcceptedAt, operation, first, result, NativeSequence + 1, changed ? 1 : 0));
        return Result.Success;
    }

    public Result ReviseTargets(OperationProvenance operation, ProgramPlan plan, ImmutableContentRef content,
        ImmutableContentRef first, ImmutableContentRef result)
    {
        var prepared = PrepareNamed(operation);
        if (!prepared.IsSuccess)
            return prepared;
        var changed = content != _content;
        Emit(new ProgramTargetsRevised(_tenantId, Id, Revision + (changed ? 1 : 0), plan,
            _content!, content, operation.AcceptedAt, operation, first, result, NativeSequence + 1, changed ? 1 : 0));
        return Result.Success;
    }

    public Result ChangeStage(OperationProvenance operation, string stage, ProgramStageSupport support,
        string rationale, ImmutableContentRef first, ImmutableContentRef result)
    {
        var prepared = PrepareNamed(operation);
        if (!prepared.IsSuccess)
            return prepared;
        var error = ProgramRules.StageError(_tenantId, Id, Stage, stage, support, rationale);
        if (error is not null)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, error));
        Emit(new ProgramStageChanged(_tenantId, Id, Revision + 1, Stage, stage, support, rationale,
            _content!, operation.AcceptedAt, operation, first, result, NativeSequence + 1, 1));
        return Result.Success;
    }

    Result PrepareNamed(OperationProvenance operation)
    {
        var guard = NativeCut.Require(this, Acceptance, operation);
        if (!guard.IsSuccess)
            return guard;
        return operation.OriginalExpectedRevision is { } expected && expected <= long.MaxValue
            ? PrepareRevise((long)expected) : Failure("A named program change requires its original business revision.");
    }

    internal void ObserveVerified(DomainEvent ev)
    {
        if (ev is ProgramCreationAttemptFenced fence)
            ApplyCreationFence(fence);
        else
            ApplyFact((IProgramFact)ev);
        NativeCut.Observe(ev, false);
    }

    protected override void Apply(DomainEvent ev)
    {
        base.Apply(ev);
        if (!ev.Metadata.IsAudit)
            NativeCut.Observe(ev, _emitting);
    }

    void Emit(DomainEvent fact)
    {
        _emitting = true;
        try
        { RaiseEvent(fact); }
        finally { _emitting = false; }
    }

    void ApplyFact(IProgramFact fact)
    {
        switch (fact)
        {
            case ProgramCreated created:
                _created = true;
                _content = created.Content;
                _initialPublication = created.CriteriaPublication;
                _initialSelectionChangedAt = created.ChangedAt;
                break;
            case ProgramRenamed renamed:
                _content = renamed.Content;
                if (renamed.ChangeCount == 1)
                    _lastChangeWasSelection = false;
                break;
            case ProgramTargetsRevised targets:
                _content = targets.Content;
                if (targets.ChangeCount == 1)
                    _lastChangeWasSelection = false;
                break;
            case ProgramStageChanged stage:
                _stage = stage.Stage;
                _lastChangeWasSelection = false;
                break;
            case ProgramRevised revised:
                _content = revised.Content;
                _lastChangeWasSelection = false;
                break;
            case ProgramCriteriaEditionSelected selected:
                if (selected.ChangeCount == 1)
                {
                    _selection = selected;
                    _lastChangeWasSelection = true;
                }
                break;
        }
        Acceptance.Observe((DomainEvent)fact);
        _revision = fact.Revision;
        _nativeSequence = fact.NativeSequence;
    }

    void ApplyCreationFence(ProgramCreationAttemptFenced fence)
    {

        _creationGeneration = fence.Generation;
        _fencedCreationIntent = fence.Operation.AuthoredIntentSha256;
        _fencedCreationActor = fence.Operation.Actor;
    }

    bool MatchesFence(OperationProvenance operation) => _fencedCreationIntent is null ||
        string.Equals(_fencedCreationIntent, operation.AuthoredIntentSha256, StringComparison.Ordinal) &&
        _fencedCreationActor is { } actor && actor.Kind == operation.Actor.Kind && actor.Id == operation.Actor.Id;

    Result Stale() => Result.Failure(CommandFailure.ForVersion(VersionedRecordRules.StaleRevision("program", Revision)).ToRequestError());
    static Result Failure(string message) => Result.Failure(new RequestError(RequestErrorKind.Conflict, message));
    static bool ValidPublication(CriteriaPublicationProof? publication) => publication is not null &&
        publication.EditionId != Uuid.Empty && publication.EventId != Uuid.Empty;
    static InvalidOperationException Invalid() => new("The program fact differs from its exact scope, revision or native transition.");
}
