using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.History;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.AdvisorCollaboration.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AdvisorCollaboration.Commands;
using Badger.Features.AdvisorCollaboration.Events;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AdvisorCollaboration.Aggregates;

/// <summary>
///     One feedback thread, identified by its tenant, program, handoff and feedback: the immutable contribution that
///     the handoff admitted, with its corrections, responses and resolution. It is materialized from the admission at
///     revision one and every later fact advances the logical revision by one; corrections preserve the original
///     contribution. The thread never loads its handoff, so revoking or closing the handoff never changes it.
/// </summary>
public sealed class AdvisorFeedbackThread : Aggregate
{
    /// <summary>Stream area of every feedback thread (the realm is the tenant).</summary>
    public const string Area = "advisor-feedback";

    /// <summary>The identity owner type of a feedback thread.</summary>
    public const string OwnerType = "AdvisorFeedbackThread";

    readonly Uuid _tenantId;
    readonly AdvisorReplayCut _cut = new();
    readonly Uuid _programId;
    readonly Uuid _handoffId;
    readonly Uuid _feedbackId;
    AdvisorFeedbackRecorded? _recorded;
    AdvisorFeedbackResolved? _resolved;
    long _revision;

    /// <summary>Opens one thread, selecting the logical operation to resolve.</summary>
    public AdvisorFeedbackThread(Uuid tenantId, Uuid programId, Uuid handoffId, Uuid feedbackId,
        Uuid selectedLogicalId = default)
        : base(IdentityOf(tenantId, programId, handoffId, feedbackId), new EventStreamAddress(tenantId.ToString(),
            Area, IdentityOf(tenantId, programId, handoffId, feedbackId).ToString()))
    {
        (_tenantId, _programId, _handoffId, _feedbackId) = (tenantId, programId, handoffId, feedbackId);
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<AdvisorFeedbackRecorded>(Apply);
        On<AdvisorFeedbackCorrected>(Apply);
        On<AdvisorFeedbackResponded>(Apply);
        On<AdvisorFeedbackResolved>(Apply);
    }

    /// <summary>The identity of the thread of a feedback on a handoff.</summary>
    public static Uuid IdentityOf(Uuid tenantId, Uuid programId, Uuid handoffId, Uuid feedbackId) =>
        AggregateIdentity.Create(OwnerType, tenantId, programId, handoffId, feedbackId);

    internal AdvisorReplayCut ReplayCut => _cut;

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The feedback identity.</summary>
    public Uuid FeedbackId => _feedbackId;

    /// <summary>The handoff the feedback was admitted on.</summary>
    public Uuid HandoffId => _handoffId;

    /// <summary>The logical revision: zero before materialization, one when recorded, plus one per later fact.</summary>
    public long Revision => _revision;

    /// <summary>True once the thread was materialized.</summary>
    public bool IsMaterialized => _recorded is not null;

    /// <summary>The materialization fact, once recorded.</summary>
    public AdvisorFeedbackRecorded? Recorded => _recorded;

    /// <summary>The resolution fact, once recorded.</summary>
    public AdvisorFeedbackResolved? Resolved => _resolved;

    public Uuid TenantId => _tenantId;
    public Uuid ProgramId => _programId;

    /// <summary>Checks that the thread can be materialized.</summary>
    public Result PrepareMaterialize() => _recorded is null
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Conflict, "The advisor feedback is already materialized."));

    /// <summary>Checks that the thread can take a write at the expected revision.</summary>
    public Result PrepareWrite(long expectedRevision)
    {
        if (_recorded is null)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound, "The advisor feedback to change was not found."));
        return expectedRevision == _revision
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The advisor feedback revision is stale; the current revision is {_revision}."));
    }

    /// <summary>Checks that the thread can be resolved at the expected revision.</summary>
    public Result PrepareResolve(long expectedRevision)
    {
        var prepared = PrepareWrite(expectedRevision);
        if (!prepared.IsSuccess)
            return prepared;
        return _resolved is null
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict, "The advisor feedback is already resolved."));
    }

    /// <summary>Materializes the admitted contribution as a receiver fact at revision one.</summary>
    public Result Materialize(OperationProvenance operation, RecordAdvisorFeedback authored, ActorReference author,
        DateTimeOffset createdAt, ImmutableContentRef intent)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(authored);
        ArgumentNullException.ThrowIfNull(intent);
        var prepared = PrepareMaterialize();
        if (!prepared.IsSuccess)
            return prepared;
        if (operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A materialization is recorded on the thread's own stream."));
        if (authored.TenantId != _tenantId || authored.ProgramId != _programId || authored.HandoffId != _handoffId ||
            authored.FeedbackId != _feedbackId)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "The admitted contribution belongs to another feedback thread."));
        var source = authored.SelectedSource ?? new AdvisorRecordVersion(authored.RecordId, authored.RecordVersionId);
        if (!AdvisorHandoffRules.FeedbackKinds.Contains(authored.Kind) || authored.RecordId == Uuid.Empty ||
            !source.HasValidIdentity || authored.SelectedSource is { IsSupported: false })
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "Feedback is a comment, change request or validation of an exact record version."));
        var append = _cut.Require(this, Acceptance, operation);
        if (!append.IsSuccess)
            return append;
        RaiseEvent(new AdvisorFeedbackRecorded(_tenantId, _programId, _handoffId, _feedbackId, authored.RecordId,
            authored.RecordVersionId, authored.Kind, author, createdAt, operation, intent,
            null, null)
        {
            SelectedSource = authored.SelectedSource,
        });
        return Result.Success;
    }

    /// <summary>Appends a correction as the root native fact of its operation.</summary>
    public Result Correct(OperationProvenance operation, Uuid correctionId, ImmutableContentRef authored, ActorReference correctedBy, DateTimeOffset correctedAt,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (correctionId == Uuid.Empty || operation.LogicalId != correctionId)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A correction is identified by its own correction id."));
        var prepared = PrepareOwn(operation, PrepareWrite);
        if (!prepared.IsSuccess)
            return prepared;
        var append = _cut.Require(this, Acceptance, operation);
        if (!append.IsSuccess)
            return append;
        RaiseEvent(new AdvisorFeedbackCorrected(_tenantId, _programId, _handoffId, _feedbackId, correctionId,
            authored, correctedBy, correctedAt, operation, firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Appends a client response as the root native fact of its operation.</summary>
    public Result Respond(OperationProvenance operation, ImmutableContentRef authored, ActorReference respondedBy,
        DateTimeOffset respondedAt, ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        var prepared = PrepareOwn(operation, PrepareWrite);
        if (!prepared.IsSuccess)
            return prepared;
        var append = _cut.Require(this, Acceptance, operation);
        if (!append.IsSuccess)
            return append;
        RaiseEvent(new AdvisorFeedbackResponded(_tenantId, _programId, _handoffId, _feedbackId, authored,
            respondedBy, respondedAt, operation, firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Resolves the thread as the root native fact of its operation.</summary>
    public Result Resolve(OperationProvenance operation, ActorReference resolvedBy, DateTimeOffset resolvedAt,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        var prepared = PrepareOwn(operation, PrepareResolve);
        if (!prepared.IsSuccess)
            return prepared;
        var append = _cut.Require(this, Acceptance, operation);
        if (!append.IsSuccess)
            return append;
        RaiseEvent(new AdvisorFeedbackResolved(_tenantId, _programId, _handoffId, _feedbackId, resolvedBy,
            resolvedAt, operation, firstResponse, operationResult));
        return Result.Success;
    }

    protected override void Apply(DomainEvent ev)
    {
        _cut.Observe(ev);
        base.Apply(ev);
    }

    void Apply(AdvisorFeedbackRecorded ev)
    {


        Acceptance.Observe(ev);

        _recorded = ev;
        _revision = 1;
    }

    void Apply(AdvisorFeedbackCorrected ev)
    {


        Acceptance.Observe(ev);
        EnsureWritable(ev.TenantId, ev.ProgramId, ev.HandoffId, ev.FeedbackId, ev.Operation);
        Advance();
    }

    void Apply(AdvisorFeedbackResponded ev)
    {


        Acceptance.Observe(ev);
        EnsureWritable(ev.TenantId, ev.ProgramId, ev.HandoffId, ev.FeedbackId, ev.Operation);
        Advance();
    }

    void Apply(AdvisorFeedbackResolved ev)
    {


        Acceptance.Observe(ev);
        EnsureWritable(ev.TenantId, ev.ProgramId, ev.HandoffId, ev.FeedbackId, ev.Operation);

        _resolved = ev;
        Advance();
    }

    bool InScope(Uuid tenantId, Uuid programId, Uuid handoffId, Uuid feedbackId) =>
        tenantId == _tenantId && programId == _programId && handoffId == _handoffId && feedbackId == _feedbackId;

    void EnsureWritable(Uuid tenantId, Uuid programId, Uuid handoffId, Uuid feedbackId, OperationProvenance operation)
    {
        if (_recorded is null || !InScope(tenantId, programId, handoffId, feedbackId) || operation.Owner != Stream)
            throw new ImmutableContentIntegrityException("A thread fact follows its materialization on its own stream.");
    }

    void Advance() => _revision++;

    Result PrepareOwn(OperationProvenance operation, Func<long, Result> prepare)
    {
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not { } expected)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A thread write is a root operation of its own thread with an expected revision."));
        return prepare((long)expected);
    }
}
