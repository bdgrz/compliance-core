using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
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
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Aggregates;

public sealed class TeamMember : Aggregate
{
    readonly Uuid _tenantId;
    readonly Uuid _teamId;
    readonly Uuid _memberId;
    bool _isAssigned;
    Uuid _membershipEpisodeId;
    Uuid _assignmentEventId;
    ulong _assignmentPosition;
    ulong _assignmentGeneration;

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    public bool IsAssigned => _isAssigned;
    public Uuid MembershipEpisodeId => _membershipEpisodeId;
    public Uuid AssignmentEventId => _assignmentEventId;
    public ulong AssignmentPosition => _assignmentPosition;

    /// <summary>Logical revision of this assignment slot: the number of facts accepted on the owner so far.</summary>
    public ulong AssignmentRevision => Version;

    /// <summary>Number of assignments ever made on this owner; the current assignment's generation while assigned.</summary>
    public ulong AssignmentGeneration => _assignmentGeneration;

    /// <summary>The member is already on the team for this episode; dispatchers that assign as a side effect continue past it.</summary>
    public static RequestError AlreadyAssignedConflict { get; } = new(RequestErrorKind.Conflict,
        "The member is already on this team for this membership episode.", false);

    public TeamMember(Uuid tenantId, Uuid teamId, Uuid memberId, Uuid selectedCommandId = default)
        : base(
            RbacIds.TeamMember(tenantId, teamId, memberId),
            new EventStreamAddress(
                tenantId.ToString(),
                "rbac-team-members",
                RbacIds.TeamMember(tenantId, teamId, memberId).ToString()))
    {
        _tenantId = tenantId;
        _teamId = teamId;
        _memberId = memberId;
        Acceptance = new NativeAcceptance(selectedCommandId);
        On<TeamMemberAssigned>(assigned => AcceptAssignment(assigned));
        On<TeamMemberRemoved>(removed => AcceptRemoval(removed));
    }

    /// <summary>
    ///     Checks the assignment guards against hydrated state without raising anything; the first half of the
    ///     native acceptance pair. Negative expectations are unconstrained and reserved for system callers.
    ///     <paramref name="removalPending" /> is true when the guard admitted a removal of this assignment that is not
    ///     applied yet, which the assignment then waits behind.
    /// </summary>
    public Result PrepareAssign(Uuid membershipEpisodeId, long expectedRevision, long expectedGeneration,
        bool removalPending = false)
    {
        if (membershipEpisodeId == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A team assignment requires its membership episode."));
        var expected = CheckExpected(expectedRevision, expectedGeneration);
        if (!expected.IsSuccess)
            return expected;
        if (!_isAssigned)
            return Result.Success;
        return _membershipEpisodeId == membershipEpisodeId
            ? removalPending ? Result.Success : Result.Failure(AlreadyAssignedConflict)
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Settle the prior membership assignment before assigning another episode."));
    }

    /// <summary>Accepts the assignment as the native fact of <paramref name="operation" />.</summary>
    public Result Assign(OperationProvenance operation, ImmutableContentRef firstResponse, Uuid membershipEpisodeId,
        long expectedRevision, long expectedGeneration)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(firstResponse);
        if (operation.LogicalId == Uuid.Empty || operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A team assignment requires its own logical operation."));
        var prepared = PrepareAssign(membershipEpisodeId, expectedRevision, expectedGeneration);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new TeamMemberAssigned(_tenantId, _teamId, _memberId, membershipEpisodeId, operation.LogicalId,
            operation, firstResponse));
        return Result.Success;
    }

    /// <summary>
    ///     Checks the removal guards against hydrated state without raising anything. An empty episode and negative
    ///     expectations are unconstrained and reserved for system callers.
    /// </summary>
    public Result PrepareRemove(Uuid membershipEpisodeId, long expectedRevision, long expectedGeneration)
    {
        var expected = CheckExpected(expectedRevision, expectedGeneration);
        if (!expected.IsSuccess)
            return expected;
        if (!_isAssigned)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound, "The member is not on this team."));
        return membershipEpisodeId != Uuid.Empty && membershipEpisodeId != _membershipEpisodeId
            ? Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The team assignment belongs to a different membership episode."))
            : Result.Success;
    }

    /// <summary>Accepts the removal as the native fact of <paramref name="operation" />.</summary>
    public Result Remove(OperationProvenance operation, ImmutableContentRef firstResponse, Uuid membershipEpisodeId,
        long expectedRevision, long expectedGeneration)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(firstResponse);
        if (operation.LogicalId == Uuid.Empty || operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A team removal requires its own logical operation."));
        var prepared = PrepareRemove(membershipEpisodeId, expectedRevision, expectedGeneration);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new TeamMemberRemoved(_tenantId, _teamId, _memberId, _membershipEpisodeId, _assignmentEventId,
            null, operation.LogicalId, operation, firstResponse));
        return Result.Success;
    }

    /// <summary>
    ///     Accepts an assignment a process receiver applies on behalf of an admitted root operation. The fact carries
    ///     no first response: the guard fact that admitted the operation owns it.
    /// </summary>
    public Result ApplyAssignment(OperationProvenance operation, Uuid membershipEpisodeId, long expectedRevision,
        long expectedGeneration)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.LogicalId == Uuid.Empty || operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A team assignment requires its own logical operation."));
        var prepared = PrepareAssign(membershipEpisodeId, expectedRevision, expectedGeneration);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new TeamMemberAssigned(_tenantId, _teamId, _memberId, membershipEpisodeId, operation.LogicalId,
            operation, null));
        return Result.Success;
    }

    /// <summary>Accepts a removal a process receiver applies on behalf of an admitted root operation.</summary>
    public Result ApplyRemoval(OperationProvenance operation, Uuid membershipEpisodeId, long expectedRevision,
        long expectedGeneration)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.LogicalId == Uuid.Empty || operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A team removal requires its own logical operation."));
        var prepared = PrepareRemove(membershipEpisodeId, expectedRevision, expectedGeneration);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new TeamMemberRemoved(_tenantId, _teamId, _memberId, _membershipEpisodeId, _assignmentEventId,
            null, operation.LogicalId, operation, null));
        return Result.Success;
    }

    /// <summary>The provenance of an operation on this owner; the owner is its own first, affected and revision scope.</summary>
    public OperationProvenance Provenance(Uuid commandId, string commandKind, ActorReference actor, string episode,
        ulong? originalExpectedRevision, string authoredIntentSha256, DateTimeOffset acceptedAt, Uuid? causationEventId = null) =>
        new(commandId, commandId, causationEventId, commandKind, actor, Stream, episode, originalExpectedRevision,
            authoredIntentSha256, acceptedAt, Stream, Stream);

    /// <summary>The provenance of a process receiver's operation, which keeps the root operation it serves.</summary>
    public OperationProvenance Provenance(Uuid logicalId, Uuid rootOperationId, Uuid? causationEventId,
        string commandKind, ActorReference actor, string episode, ulong? originalExpectedRevision,
        string authoredIntentSha256, DateTimeOffset acceptedAt) =>
        new(logicalId, rootOperationId, causationEventId, commandKind, actor, Stream, episode,
            originalExpectedRevision, authoredIntentSha256, acceptedAt, Stream, Stream);

    internal Result RemoveForRetirement(MembershipTerminationProof proof, Uuid assignmentEventId, Uuid relationshipId,
        DateTimeOffset acceptedAt)
    {
        if (proof.TenantId != _tenantId || proof.MemberId != _memberId ||
            proof.MembershipEpisodeId == Uuid.Empty || proof.EventId == Uuid.Empty || assignmentEventId == Uuid.Empty ||
            relationshipId == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "Exact retirement and assignment proofs are required."));
        if (Version == 0)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The proven team assignment is not available yet.", isTransient: true));
        if (!_isAssigned || _membershipEpisodeId != proof.MembershipEpisodeId || _assignmentEventId != assignmentEventId)
            return Result.Success;
        var operation = Provenance(relationshipId, "CleanupRetiredMembershipRelationship",
            ActorReference.ForSystemProcess("system", "system"), proof.MembershipEpisodeId.ToString(), null,
            ContentDigest.Sha256(System.Text.Encoding.UTF8.GetBytes(
                $"{relationshipId}:{assignmentEventId}:{proof.EventId}")), acceptedAt, proof.EventId);
        RaiseEvent(new TeamMemberRemoved(_tenantId, _teamId, _memberId, _membershipEpisodeId,
            _assignmentEventId, proof.EventId, relationshipId, operation, null));
        return Result.Success;
    }

    Result CheckExpected(long expectedRevision, long expectedGeneration)
    {
        if (expectedRevision >= 0 && (ulong)expectedRevision != AssignmentRevision ||
            expectedGeneration >= 0 && (ulong)expectedGeneration != _assignmentGeneration)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The team assignment changed since it was read."));
        return Result.Success;
    }

    void RequireOwnOperation(Uuid commandId, OperationProvenance operation)
    {
        if (commandId == Uuid.Empty || operation.LogicalId != commandId || operation.Owner != Stream)
            throw new InvalidOperationException(
                "A team assignment fact must accept its own logical operation on this owner.");
    }

    void AcceptAssignment(TeamMemberAssigned assigned)
    {
        RequireIdentity(assigned.TenantId, assigned.TeamId, assigned.MemberId);
        if (assigned.MembershipEpisodeId == Uuid.Empty)
            throw new InvalidOperationException("A team assignment requires a membership episode.");
        RequireOwnOperation(assigned.CommandId, assigned.Operation);
        Acceptance.Observe(assigned);
        _isAssigned = true;
        _assignmentGeneration++;
        _membershipEpisodeId = assigned.MembershipEpisodeId;
        _assignmentEventId = assigned.Metadata.EventId;
        _assignmentPosition = assigned.Metadata.AggregateVersion - 1;
    }

    void AcceptRemoval(TeamMemberRemoved removed)
    {
        RequireIdentity(removed.TenantId, removed.TeamId, removed.MemberId);
        if (!_isAssigned || removed.MembershipEpisodeId != _membershipEpisodeId ||
            removed.AssignmentEventId != _assignmentEventId)
            throw new InvalidOperationException("A team removal must identify the current assignment.");
        RequireOwnOperation(removed.CommandId, removed.Operation);
        Acceptance.Observe(removed);
        _isAssigned = false;
        _membershipEpisodeId = Uuid.Empty;
        _assignmentEventId = Uuid.Empty;
    }

    void RequireIdentity(Uuid tenantId, Uuid teamId, Uuid memberId)
    {
        if (tenantId != _tenantId || teamId != _teamId || memberId != _memberId)
            throw new InvalidOperationException("A team member fact must identify this tenant, team, and member.");
    }
}
