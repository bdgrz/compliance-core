using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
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
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Events;
using Badger.Features.Exports.Commands;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Aggregates;

/// <summary>Permanent practice authority, live reservations and one selected historical receipt for one subject/client.</summary>
public sealed class PracticeIndependenceCommitment : Aggregate, ISourceUseOwner
{
    public const string Area = "client-practice-commitments";
    public const string Advisory = "advisory";
    public const string Attest = "attest";

    readonly Dictionary<SourceUseSlot, PracticeIndependenceCommitted> _liveCommitted = [];
    PracticeIndependenceCommitted? _first;
    PracticeIndependenceCommitted? _latest;
    PracticeIndependenceCommitted? _selected;
    ulong _revision;

    public PracticeIndependenceCommitment(Uuid tenantId, PracticeSubjectKind kind, Uuid subjectId,
        Uuid selectedLogicalId = default, string? practice = null, Uuid engagementId = default,
        ReservationKey? selectedReservation = null)
        : base(AggregateIdentity.Create(nameof(PracticeIndependenceCommitment), tenantId, PracticeSubjects.Wire(kind), subjectId),
            new EventStreamAddress(tenantId.ToString(), Area, PracticeSubjects.Resource(kind, subjectId)))
    {
        TenantId = tenantId;
        Kind = kind;
        SubjectId = subjectId;
        IntendedPractice = practice;
        IntendedEngagementId = engagementId;
        SelectedReservation = selectedReservation;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        Uses = new SourceUseReservations(Stream);
        On<PracticeIndependenceReserved>(reserved => ApplyReservation(reserved));
        On<PracticeIndependenceCommitted>(committed => ApplyCommitment(committed));
        On<PracticeIndependenceReservationSettled>(settled => ApplySettlement(settled));
    }

    public SourceUseReservations Uses { get; }
    public Uuid TenantId { get; }
    public PracticeSubjectKind Kind { get; }
    public Uuid SubjectId { get; }
    public NativeAcceptance Acceptance { get; }
    internal string? IntendedPractice { get; }
    internal Uuid IntendedEngagementId { get; }
    public ReservationKey? SelectedReservation { get; }
    public string? Practice => _first?.Practice;
    public bool IsCommitted => _first is not null;
    public ulong Revision => _revision;
    public PracticeIndependenceCommitted? FirstCommitment => _first;
    internal PracticeIndependenceCommitted? LatestCommitment => _latest;
    internal IReadOnlyDictionary<SourceUseSlot, PracticeIndependenceCommitted> LiveCommitted => _liveCommitted;
    internal FirmIndependenceReplayCut ReplayCut { get; } = new();

    /// <summary>A live or explicitly selected commitment, including its first-owner/generation identity.</summary>
    public PracticeIndependenceCommitted? CommitmentOf(ReservationKey key)
    {
        var slot = SourceUseSlot.Of(Stream, key);
        if (_liveCommitted.TryGetValue(slot, out var live))
            return live;
        if (SelectedReservation == key)
            return _selected;
        if (Version == 0)
            return null;
        throw new InvalidOperationException("Historical practice commitment lookup requires explicit exact reservation selection.");
    }

    public bool Serves(string practice) => Practice == practice;

    public Result PrepareReservation(Uuid rootOperationId, string practice)
    {
        if (practice is not (Advisory or Attest))
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "The practice is invalid."));
        if (Practice is not null && Practice != practice)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The subject permanently serves the opposite practice for this client."));
        return ActiveReservations().Any(other => other.Practice != practice)
            ? Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Another operation holds the opposite practice for this subject; retry after it settles.", true))
            : Result.Success;
    }

    public Result Reserve(OperationProvenance operation, ImmutableContentRef intent, long generation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (operation.Owner != Stream || operation.LogicalId == Uuid.Empty || operation.RootOperationId == Uuid.Empty || generation < 0 ||
            IntendedPractice is null || IntendedEngagementId == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A reservation is recorded on its subject for a declared practice and engagement."));
        var ready = PrepareReservation(operation.RootOperationId, IntendedPractice);
        if (!ready.IsSuccess)
            return ready;
        Uses.RequireForAppend(SourceUsePurpose.ActualStaffAssignment, operation, generation, Version, CommittedStreamPosition);
        var cut = ReplayCut.Require(this, Acceptance, operation);
        if (!cut.IsSuccess)
            return cut;
        RaiseEvent(new PracticeIndependenceReserved(Stream, (long)_revision, generation, intent, null, operation,
            null, null, IntendedPractice, IntendedEngagementId));
        return Result.Success;
    }

    public Result Commit(OperationProvenance operation, ImmutableContentRef intent, long generation, string practice,
        Uuid engagementId)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (operation.Owner != Stream || operation.LogicalId == Uuid.Empty || operation.RootOperationId == Uuid.Empty || generation < 0)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "A commitment is recorded on its subject stream."));
        var slot = Slot(operation, generation);
        var reservation = ActiveReservations().SingleOrDefault(value => Slot(value.Operation, value.Generation) == slot);
        if (reservation is null)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The exact active reservation of this operation is not held.", true));
        if (reservation.Practice != practice || reservation.EngagementId != engagementId ||
            !SameRoot(operation, reservation.Operation) ||
            Practice is not null && Practice != practice || _liveCommitted.ContainsKey(slot))
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The commitment differs from its exact reservation or is already permanent."));
        var cut = ReplayCut.Require(this, Acceptance, operation);
        if (!cut.IsSuccess)
            return cut;
        RaiseEvent(new PracticeIndependenceCommitted(Stream, (long)_revision + 1, generation, intent, null,
            operation, null, null, practice, engagementId));
        return Result.Success;
    }

    public Result SettleReservation(OperationProvenance operation, ImmutableContentRef intent, long generation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (operation.Owner != Stream || operation.LogicalId == Uuid.Empty || operation.RootOperationId == Uuid.Empty || generation < 0)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "A settlement is recorded on its subject stream."));
        Uses.RequireForAppend(SourceUsePurpose.ActualStaffAssignment, operation, generation, Version, CommittedStreamPosition);
        var cut = ReplayCut.Require(this, Acceptance, operation);
        if (!cut.IsSuccess)
            return cut;
        RaiseEvent(new PracticeIndependenceReservationSettled(Stream, (long)_revision, generation, intent, null,
            operation, null, null));
        return Result.Success;
    }

    IEnumerable<PracticeIndependenceReserved> ActiveReservations() => Uses.ActiveUses.Select(entry => entry.GrantFact)
        .OfType<PracticeIndependenceReserved>();
    static bool SameRoot(OperationProvenance terminal, OperationProvenance source) =>
        terminal.RootOperationId == source.RootOperationId &&
        (terminal.FirstOwner ?? terminal.Owner) == (source.FirstOwner ?? source.Owner) &&
        terminal.Actor == source.Actor && terminal.Episode == source.Episode &&
        terminal.OriginalExpectedRevision == source.OriginalExpectedRevision &&
        terminal.AuthoredIntentSha256 == source.AuthoredIntentSha256 &&
        terminal.AffectedOwner == source.AffectedOwner && terminal.ExpectedRevisionOwner == source.ExpectedRevisionOwner;
    SourceUseSlot Slot(OperationProvenance operation, long generation) =>
        SourceUseSlot.Of(Stream, SourceUsePurpose.ActualStaffAssignment, operation, generation);

    void ApplyReservation(PracticeIndependenceReserved reserved)
    {
        RequireFactIdentity(reserved.Owner, reserved.Operation, reserved.Generation);
        if (reserved.Revision != (long)_revision || reserved.EngagementId == Uuid.Empty ||
            reserved.Practice is not (Advisory or Attest) ||
            _first is not null && _first.Practice != reserved.Practice ||
            ActiveReservations().Any(other => other.Practice != reserved.Practice))
            throw new InvalidOperationException("A practice reservation must match its owner, current revision, and practice authority.");

        Acceptance.Observe(reserved);
        Uses.ApplyGranted(SourceUsePurpose.ActualStaffAssignment, reserved);
    }

    void ApplyCommitment(PracticeIndependenceCommitted committed)
    {
        RequireFactIdentity(committed.Owner, committed.Operation, committed.Generation);
        var slot = Slot(committed.Operation, committed.Generation);
        var reservation = ActiveReservations().SingleOrDefault(value => Slot(value.Operation, value.Generation) == slot);
        if (committed.Revision != (long)_revision + 1 || committed.EngagementId == Uuid.Empty ||
            committed.Practice is not (Advisory or Attest) || reservation is null ||
            reservation.Practice != committed.Practice || reservation.EngagementId != committed.EngagementId ||
            !SameRoot(committed.Operation, reservation.Operation) ||
            _first is not null && _first.Practice != committed.Practice || _liveCommitted.ContainsKey(slot))
            throw new InvalidOperationException("A permanent practice commitment must follow its exact live reservation.");

        Acceptance.Observe(committed);
        _liveCommitted.Add(slot, committed);
        _first ??= committed;
        _latest = committed;
        _revision++;
        if (SelectedReservation is { } selected && SourceUseSlot.Of(Stream, selected) == slot)
            _selected = committed;
    }

    void ApplySettlement(PracticeIndependenceReservationSettled settled)
    {
        RequireFactIdentity(settled.Owner, settled.Operation, settled.Generation);
        if (settled.Revision != (long)_revision)
            throw new InvalidOperationException("A practice reservation settlement must match its current owner revision.");

        Acceptance.Observe(settled);
        Uses.ApplySettled(SourceUsePurpose.ActualStaffAssignment, settled);
        _liveCommitted.Remove(Slot(settled.Operation, settled.Generation));
    }

    void RequireFactIdentity(EventStreamAddress owner, OperationProvenance operation, long generation)
    {
        if (owner != Stream || operation is null || operation.Owner != Stream || operation.LogicalId == Uuid.Empty ||
            operation.RootOperationId == Uuid.Empty || generation < 0)
            throw new InvalidOperationException("A practice fact must identify this owner and a valid operation generation.");
    }

    protected override void Apply(DomainEvent ev)
    {
        if (!ev.Metadata.IsAudit)
            ReplayCut.Observe(ev);
        base.Apply(ev);
        Uses.ObserveOwnerFact(ev);
    }
}
