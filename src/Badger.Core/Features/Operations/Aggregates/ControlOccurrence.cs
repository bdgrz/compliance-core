using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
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
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Rules;
using Badger.Features.Versioning.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Operations.Aggregates;

/// <summary>
///     One control occurrence for one canonical business window: its single materialization, every attestation
///     version and every review decision. The identity derives from the tenant, program, control and window only, so
///     the stream exists once however many generators select the window. The logical revision counts the facts of
///     this occurrence only. The rules over attestation and review content are decided by the caller from
///     <see cref="ControlOccurrenceState" /> and re-checked here against the revision.
/// </summary>
public sealed class ControlOccurrence : Aggregate
{
    /// <summary>Stream area of every control occurrence (the realm is the tenant).</summary>
    public const string Area = "control-occurrences";

    readonly Uuid _tenantId;
    readonly Uuid _programId;
    readonly Uuid _controlId;
    DomainEvent? _latest;
    ControlOccurrenceOpened? _opened;
    long _revision;
    int _attestations;
    string? _reviewOutcome;
    bool _cancelled;

    /// <summary>Opens the occurrence with a known id, selecting the logical operation to resolve.</summary>
    public ControlOccurrence(Uuid tenantId, Uuid programId, Uuid controlId, Uuid occurrenceId,
        Uuid selectedLogicalId = default)
        : base(occurrenceId, new EventStreamAddress(tenantId.ToString(), Area, occurrenceId.ToString()))
    {
        (_tenantId, _programId, _controlId) = (tenantId, programId, controlId);
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<ControlOccurrenceOpened>(Apply);
        On<ControlOccurrenceAttested>(Apply);
        On<ControlOccurrenceReviewed>(Apply);
        On<ControlOccurrenceCancelled>(Apply);
    }

    /// <summary>Opens the occurrence of a business window.</summary>
    public ControlOccurrence(Uuid tenantId, Uuid programId, Uuid controlId, ControlBusinessWindow window,
        Uuid selectedLogicalId = default)
        : this(tenantId, programId, controlId, ControlOccurrenceIdentity.Of(tenantId, programId, controlId, window),
            selectedLogicalId)
    {
    }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The tenant of this exact owner.</summary>
    public Uuid TenantId => _tenantId;

    /// <summary>The program this occurrence belongs to.</summary>
    public Uuid ProgramId => _programId;

    /// <summary>The control this occurrence belongs to.</summary>
    public Uuid ControlId => _controlId;

    /// <summary>The logical revision: the number of facts of this occurrence.</summary>
    public long Revision => _revision;

    /// <summary>The materialization fact, once recorded.</summary>
    public ControlOccurrenceOpened? Opened => _opened;

    /// <summary>The number of attestation versions recorded so far.</summary>
    public int AttestationCount => _attestations;

    /// <summary>The latest exact native fact at this command cut.</summary>
    public DomainEvent? Latest => _latest;

    /// <summary>The deterministic id of the next attestation version.</summary>
    public Uuid NextAttestationId => Uuid.CreateVersion5(Id, "attestation-" +
        (_attestations + 1).ToString(CultureInfo.InvariantCulture));

    /// <summary>Checks the direct opening guards without raising anything.</summary>
    public Result PrepareOpen(long expectedRevision)
    {
        if (_opened is not null)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The occurrence for this business window is already materialized."));
        return expectedRevision == _revision ? Result.Success : Stale();
    }

    /// <summary>Opens the occurrence as a direct root native fact of its operation.</summary>
    public Result Open(OperationProvenance operation, ControlOccurrenceTerms terms, ImmutableContentRef creationIntent,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(terms);
        ArgumentNullException.ThrowIfNull(creationIntent);
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not { } expected)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "An opening is a root operation of its own occurrence with an expected revision."));
        var prepared = PrepareOpen((long)expected);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseOpened(operation, terms, creationIntent, firstResponse, operationResult);
        return Result.Success;
    }

    /// <summary>Materializes the occurrence as a receiver fact; the caller proved it was not materialized.</summary>
    public Result Materialize(OperationProvenance operation, ControlOccurrenceTerms terms,
        ImmutableContentRef creationIntent)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(terms);
        ArgumentNullException.ThrowIfNull(creationIntent);
        if (operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A materialization is recorded on the occurrence's own stream."));
        if (_opened is not null)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The occurrence for this business window is already materialized."));
        RaiseOpened(operation, terms, creationIntent, null, null);
        return Result.Success;
    }

    /// <summary>Checks the attestation guards without raising anything; an unmaterialized occurrence is at revision zero.</summary>
    public Result PrepareProof(long expectedRevision, bool mayMaterialize)
    {
        if (_cancelled)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict, "The occurrence is cancelled."));
        if (_opened is null && !mayMaterialize)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound, "The control occurrence was not found."));
        return expectedRevision == _revision ? Result.Success : Stale();
    }

    /// <summary>
    ///     Records an attestation or correction as the root native fact of its operation. An expected occurrence that
    ///     is not materialized yet is materialized first, in the same batch, from <paramref name="materialize" />.
    /// </summary>
    public Result Attest(OperationProvenance operation, ImmutableContentRef attestation,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult, ControlOccurrenceMaterialization? materialize)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(attestation);
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not { } expected)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A proof is a root operation of its own occurrence with an expected revision."));
        var prepared = PrepareProof((long)expected, materialize is not null);
        if (!prepared.IsSuccess)
            return prepared;
        if (_attestations > 0 && (_latest is not ControlOccurrenceReviewed || _reviewOutcome != "returned"))
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Only a returned attestation can be corrected."));
        if (_opened is null)
            RaiseOpened(materialize!.Operation, materialize.Terms, materialize.CreationIntent, null, null);
        RaiseEvent(new ControlOccurrenceAttested(_tenantId, _programId, _controlId, Id, _revision + 1, attestation,
            operation, firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Records a review decision as the root native fact of its operation.</summary>
    public Result Review(OperationProvenance operation, ImmutableContentRef review, ImmutableContentRef firstResponse,
        ImmutableContentRef operationResult, string outcome = "approved")
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(review);
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not { } expected)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A review is a root operation of its own occurrence with an expected revision."));
        var prepared = PrepareProof((long)expected, false);
        if (!prepared.IsSuccess)
            return prepared;
        if (_latest is not ControlOccurrenceAttested &&
            (_latest is not ControlOccurrenceReviewed || _reviewOutcome != "deferred"))
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "A review needs an attestation that is awaiting review or whose review was deferred."));
        if (outcome is not ("accepted" or "approved" or "returned" or "action_requested" or "deferred"))
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "The review outcome is invalid."));
        RaiseEvent(new ControlOccurrenceReviewed(_tenantId, _programId, _controlId, Id, _revision + 1, review,
            operation, firstResponse, operationResult, outcome));
        return Result.Success;
    }

    /// <summary>Cancels only open or returned work; submitted and reviewed proof remains final.</summary>
    public Result Cancel(OperationProvenance operation, string reason, ImmutableContentRef? firstResponse,
        ImmutableContentRef? operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not { } expected ||
            string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 4000)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A cancellation requires its own operation, expected revision, and bounded reason."));
        var prepared = PrepareProof((long)expected, false);
        if (!prepared.IsSuccess)
            return prepared;
        if (_latest is not ControlOccurrenceOpened &&
            (_latest is not ControlOccurrenceReviewed || _reviewOutcome != "returned"))
            return Result.Failure(new RequestError(RequestErrorKind.Conflict, "Only an open occurrence may be cancelled."));
        RaiseEvent(new ControlOccurrenceCancelled(_tenantId, _programId, _controlId, Id, _revision + 1,
            reason.Trim(), operation, firstResponse, operationResult));
        return Result.Success;
    }

    void RaiseOpened(OperationProvenance operation, ControlOccurrenceTerms terms, ImmutableContentRef creationIntent,
        ImmutableContentRef? firstResponse, ImmutableContentRef? operationResult) =>
        RaiseEvent(new ControlOccurrenceOpened(_tenantId, _programId, _controlId, Id, _revision + 1, terms.Kind,
            terms.ControlVersionId, terms.PlanVersionId, terms.PeriodStart, terms.PeriodEnd, terms.DueOn,
            terms.Trigger, terms.Assignee, terms.OpenedBy, terms.OpenedAt, operation, terms.Window, creationIntent,
            creationIntent, firstResponse, operationResult));

    void Apply(ControlOccurrenceOpened ev)
    {
        Acceptance.Observe(ev);

        _opened = ev;
        _revision = ev.Revision;
        _latest = ev;
    }

    void Apply(ControlOccurrenceAttested ev)
    {
        Acceptance.Observe(ev);

        _attestations++;
        _revision = ev.Revision;
        _latest = ev;
    }

    void Apply(ControlOccurrenceReviewed ev)
    {
        Acceptance.Observe(ev);

        _reviewOutcome = ev.Outcome;
        _revision = ev.Revision;
        _latest = ev;
    }

    void Apply(ControlOccurrenceCancelled ev)
    {
        Acceptance.Observe(ev);
        _cancelled = true;
        _revision = ev.Revision;
        _latest = ev;
    }

    Result Stale() => Result.Failure(VersionedRecordRules.StaleRevision("control occurrence", _revision)
        .ToRequestError());
}
