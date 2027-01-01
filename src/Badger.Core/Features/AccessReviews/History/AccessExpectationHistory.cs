using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessReviews.History;

/// <summary>Verifies complete immutable expectation-line history outside compact command authority.</summary>
public static class AccessExpectationHistory
{
    public static async Task<IReadOnlyList<DomainEvent>> ReadAsync(IDomainEventReader events, AccessExpectation owner,
        CancellationToken ct = default)
    {
        var facts = await NativeOwnerHistory.ReadAsync<DomainEvent>(events, owner, ct).ConfigureAwait(false);
        var digest = AccessReviewReplayDigest.Empty;
        var logicalIds = new HashSet<Uuid>();
        var proposed = new Dictionary<Uuid, Uuid>();
        var approved = new HashSet<Uuid>();
        Uuid? system = null;
        long revision = 0;
        foreach (var fact in facts)
        {
            if (fact is not INativeOperationFact native || native.Operation.Owner != owner.Stream ||
                native.Operation.LogicalId == Uuid.Empty || !logicalIds.Add(native.Operation.LogicalId) ||
                native.Operation.Actor is not { Kind: "member" } actor ||
                !Uuid.TryParse(actor.Id, CultureInfo.InvariantCulture, out var actorId) || actorId == Uuid.Empty)
                throw Invalid("The expectation history has another owner or repeated logical operation.");
            digest = AccessReviewReplayDigest.Append(digest, fact);
            if (native.Operation.LogicalId == owner.Acceptance.SelectedLogicalId &&
                (owner.Acceptance.SelectedFact is not { } selected || selected.GetType() != fact.GetType() ||
                    !selected.Equals(fact) || selected.Metadata != fact.Metadata))
                throw Invalid("The selected expectation acceptance differs from its actual payload and complete metadata.");
            var operation = native.Operation;
            bool valid;
            switch (fact)
            {
                case AccessExpectationProposed proposal:
                    valid = Scope(proposal.TenantId, proposal.SystemInstanceId, proposal.Revision) &&
                        (revision != 0 || operation.LogicalId == owner.Id) &&
                        proposal.ProposerMemberId == actorId && proposed.TryAdd(operation.LogicalId, proposal.ProposerMemberId) &&
                        NativeOwnerHistory.IsOwnRoot(owner, operation, nameof(ProposeAccessExpectation), (ulong)revision);
                    system ??= proposal.SystemInstanceId;
                    break;
                case AccessExpectationApproved approval:
                    valid = Scope(approval.TenantId, approval.SystemInstanceId, approval.Revision) &&
                        proposed.TryGetValue(approval.ExpectationId, out var proposerId) && approved.Add(approval.ExpectationId) &&
                        (proposerId != actorId || approval.SeparationOfDutiesWaiverId is { } waiver && waiver != Uuid.Empty) &&
                        approval.ApprovedBy == operation.Actor && approval.ApprovedAt == operation.AcceptedAt &&
                        NativeOwnerHistory.IsOwnRoot(owner, operation, nameof(ApproveAccessExpectation), (ulong)revision);
                    break;
                case AccessExpectationExceptionRecorded exception:
                    valid = Scope(exception.TenantId, exception.SystemInstanceId, exception.Revision) &&
                        NativeOwnerHistory.IsOwnRoot(owner, operation, nameof(ExemptAccessExpectation), (ulong)revision);
                    break;
                default:
                    valid = false;
                    break;
            }
            if (!valid)
                throw Invalid("The expectation history has another scope, predecessor, revision or native root binding.");
            revision++;
        }
        if (revision != owner.Revision || system != owner.SystemInstanceId || (facts.Count == 0) != (owner.Latest is null) ||
            facts.Count != 0 && ContentDigest.Sha256(facts[^1], facts[^1].GetType()) !=
                ContentDigest.Sha256(owner.Latest!, owner.Latest!.GetType()))
            throw Invalid("The full expectation history differs from compact current authority.");
        owner.ReplayCut.Confirm(owner, digest);
        ct.ThrowIfCancellationRequested();
        return Array.AsReadOnly(facts.ToArray());

        bool Scope(Uuid tenant, Uuid instance, long next) => tenant == owner.TenantId && instance != Uuid.Empty &&
            (system is null || system == instance) && next == revision + 1;
    }

    static ImmutableContentIntegrityException Invalid(string message) => new(message);
}
