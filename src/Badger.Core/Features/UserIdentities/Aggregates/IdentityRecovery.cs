using Cntryl.Portia;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Processes;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Events;
namespace Badger.Features.UserIdentities.Aggregates;

/// <summary>
///     The owner of one identity recovery challenge. It materializes the immutable both-proof-verified candidate,
///     accepts the swap only after both identity slots are protected, and completes it forward; before acceptance
///     a definite conflict rejects the preparation and fences every delayed receiver. Stream identity is the
///     challenge, so a later challenge can never rewrite an earlier recovery.
/// </summary>
public sealed class IdentityRecovery : Aggregate
{
    /// <summary>The one generation a challenge freezes.</summary>
    public const long FrozenGeneration = 1;

    IdentityRecoveryPrepared? _prepared;

    /// <summary>Hydrates the recovery of one challenge for the receiver command selected by <paramref name="selectedCommandId" />.</summary>
    public IdentityRecovery(Uuid challengeId, Uuid selectedCommandId = default)
        : base(challengeId, new EventStreamAddress("bdgrz", "identity-recoveries", challengeId.ToString()))
    {
        Acceptance = new NativeAcceptance(selectedCommandId);
        On<IdentityRecoveryPrepared>(fact =>
        {
            Acceptance.Observe(fact);
            Require(fact, Stage.None);
            _prepared = fact;
            State = Stage.Prepared;
        });
        On<IdentityRecoveryAccepted>(fact =>
        {
            Acceptance.Observe(fact);
            Require(fact, Stage.Prepared);
            State = Stage.Accepted;
        });
        On<IdentityRecoveryCompleted>(fact =>
        {
            Acceptance.Observe(fact);
            Require(fact, Stage.Accepted);
            State = Stage.Completed;
        });
        On<IdentityRecoveryPreparationRejected>(fact =>
        {
            Acceptance.Observe(fact);
            Require(fact, Stage.Prepared);
            State = Stage.Rejected;
        });
    }

    /// <summary>Where the recovery stands.</summary>
    public enum Stage
    {
        /// <summary>Nothing was materialized yet.</summary>
        None,

        /// <summary>The candidate is frozen; the swap is not accepted.</summary>
        Prepared,

        /// <summary>The swap is accepted and completes forward.</summary>
        Accepted,

        /// <summary>The swap finished.</summary>
        Completed,

        /// <summary>The preparation was rejected before acceptance.</summary>
        Rejected,
    }

    /// <summary>Acceptance of the receiver command this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The current stage.</summary>
    public Stage State { get; private set; }

    /// <summary>The frozen intent of the prepared candidate; null until it is prepared.</summary>
    public ImmutableContentRef? Intent => _prepared?.Intent;

    /// <summary>Freezes the candidate. A challenge freezes exactly one candidate.</summary>
    public Result Materialize(OperationProvenance operation, ImmutableContentRef intent, ImmutableContentRef? sourceProofs)
    {
        if (State != Stage.None)
            return Failure("The recovery candidate was already frozen.");
        Raise(new IdentityRecoveryPrepared(Stream, (long)Version, FrozenGeneration, intent, sourceProofs, operation,
            Challenge, null, null));
        return Result.Success;
    }

    /// <summary>Accepts the swap once both identity slots are protected. A rejected preparation can never be accepted.</summary>
    public Result Accept(OperationProvenance operation, ImmutableContentRef intent, ImmutableContentRef? protectionProofs)
    {
        if (State != Stage.Prepared || intent != _prepared!.Intent)
            return Failure("Only the frozen, unrejected preparation can be accepted.");
        Raise(new IdentityRecoveryAccepted(Stream, (long)Version, FrozenGeneration, intent, protectionProofs, operation,
            Challenge, null, null));
        return Result.Success;
    }

    /// <summary>Completes the accepted swap.</summary>
    public Result Complete(OperationProvenance operation, ImmutableContentRef intent, ImmutableContentRef? completionProofs)
    {
        if (State != Stage.Accepted || intent != _prepared!.Intent)
            return Failure("Only the accepted swap can be completed.");
        Raise(new IdentityRecoveryCompleted(Stream, (long)Version, FrozenGeneration, intent, completionProofs, operation,
            Challenge, null, null));
        return Result.Success;
    }

    /// <summary>Rejects the preparation before acceptance; an accepted swap recovers forward and cannot be rejected.</summary>
    public Result Reject(OperationProvenance operation, ImmutableContentRef intent, ImmutableContentRef? conflictProof)
    {
        if (State != Stage.Prepared || intent != _prepared!.Intent)
            return Failure("Only a prepared, not yet accepted recovery can be rejected.");
        Raise(new IdentityRecoveryPreparationRejected(Stream, (long)Version, FrozenGeneration, intent, conflictProof,
            operation, Challenge, null, null));
        return Result.Success;
    }

    Uuid Challenge => Id;

    void Raise(DomainEvent fact) => RaiseEvent(fact);

    void Require(IIdentityRecoveryFact fact, Stage expected)
    {
        if (State != expected || fact.Owner != Stream || fact.ChallengeId != Id ||
            fact.Generation != FrozenGeneration || _prepared is not null && fact.Intent != _prepared.Intent)
            throw new InvalidOperationException(
                $"{fact.GetType().Name} does not follow the {State} identity recovery of its challenge.");
    }

    static Result Failure(string message) =>
        Result.Failure(new RequestError(RequestErrorKind.Conflict, message, false));
}
