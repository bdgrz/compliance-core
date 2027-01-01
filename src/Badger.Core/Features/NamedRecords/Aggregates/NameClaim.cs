using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.NamedRecords.Aggregates;

/// <summary>
///     The authoritative unique active-name reservation of one normalized name. It is held by at most one record
///     stream at a time, tagged with the change generation that last pinned it. A holder may re-pin its own claim for
///     a later generation; a different record is refused; a release only takes effect for the exact holder and
///     generation, so a delayed release can never free a name a later change pinned.
/// </summary>
public abstract class NameClaim : Aggregate
{
    EventStreamAddress? _holder;
    long _heldGeneration;

    /// <summary>Opens the claim owner for the logical operation this hydration was selected for.</summary>
    protected NameClaim(Uuid id, EventStreamAddress stream, Uuid selectedLogicalId) : base(id, stream)
    {
        Acceptance = new NativeAcceptance(selectedLogicalId);
    }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The record stream holding the name, or null when it is free.</summary>
    public EventStreamAddress? Holder => _holder;

    /// <summary>The change generation that last pinned the claim.</summary>
    public long HeldGeneration => _heldGeneration;

    /// <summary>What a claim by <paramref name="holder" /> at <paramref name="generation" /> would meet.</summary>
    public ClaimVerdict EvaluateClaim(EventStreamAddress holder, long generation)
    {
        ArgumentNullException.ThrowIfNull(holder);
        if (_holder is null)
            return ClaimVerdict.Free;
        if (_holder != holder)
            return ClaimVerdict.Taken;
        return generation >= _heldGeneration ? ClaimVerdict.Pin : ClaimVerdict.Superseded;
    }

    /// <summary>True when the claim is held by exactly this holder and generation.</summary>
    public bool IsHeldBy(EventStreamAddress holder, long generation) =>
        _holder == holder && _heldGeneration == generation;

    /// <summary>
    ///     Claims or re-pins the name as the native fact of <paramref name="operation" />. Each concrete owner raises
    ///     its own typed fact after <see cref="CheckClaim" /> passed.
    /// </summary>
    public abstract Result Claim(OperationProvenance operation, EventStreamAddress holder, long expectedRevision,
        long generation, ImmutableContentRef intent);

    /// <summary>Releases the name as the native fact of <paramref name="operation" /> when the exact holder and generation hold it.</summary>
    public abstract Result Release(OperationProvenance operation, EventStreamAddress holder, long expectedRevision,
        long generation, ImmutableContentRef intent);

    /// <summary>Checks a claim: its own logical operation and a name that is free or pinned by the same holder.</summary>
    protected Result CheckClaim(OperationProvenance operation, EventStreamAddress holder, long generation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.LogicalId == Uuid.Empty || operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A name claim requires its own logical operation."));
        return EvaluateClaim(holder, generation) is ClaimVerdict.Free or ClaimVerdict.Pin
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict, "The name is not available.", false));
    }

    /// <summary>Checks a release: its own logical operation and the exact holder and generation.</summary>
    protected Result CheckRelease(OperationProvenance operation, EventStreamAddress holder, long generation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.LogicalId == Uuid.Empty || operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A name release requires its own logical operation."));
        return IsHeldBy(holder, generation)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict, "The name is not held by this change.", false));
    }

    /// <summary>Reducer of the claimed fact.</summary>
    protected void ObserveClaimed(INamedRecordFact fact)
    {
        Acceptance.Observe((DomainEvent)fact);
        if (fact.Operation.Owner != Stream || EvaluateClaim(fact.Owner, fact.Generation) is not
            (ClaimVerdict.Free or ClaimVerdict.Pin))
            throw new InvalidOperationException("A name claim must be free or re-pinned by its holder.");
        _holder = fact.Owner;
        _heldGeneration = fact.Generation;
    }

    /// <summary>Reducer of the released fact.</summary>
    protected void ObserveReleased(INamedRecordFact fact)
    {
        Acceptance.Observe((DomainEvent)fact);
        if (fact.Operation.Owner != Stream || !IsHeldBy(fact.Owner, fact.Generation))
            throw new InvalidOperationException("A name release must come from the exact holder and generation.");
        _holder = null;
        _heldGeneration = 0;
    }
}

/// <summary>What a claim attempt would meet on a name claim owner.</summary>
public enum ClaimVerdict
{
    /// <summary>Nobody holds the name.</summary>
    Free,

    /// <summary>The same record holds the name from an earlier or equal generation; the claim re-pins it.</summary>
    Pin,

    /// <summary>The same record already pinned the name for a later generation.</summary>
    Superseded,

    /// <summary>Another record holds the name.</summary>
    Taken,
}
