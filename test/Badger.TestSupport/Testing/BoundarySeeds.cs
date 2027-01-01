using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Boundaries.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Boundaries.Aggregates;
using Badger.Features.Boundaries.Commands;
using Badger.Features.Boundaries.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.Responsibilities.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Testing;

static class BoundarySeeds
{
    public static Task WriteAsync(IAggregateWriter writer, IImmutableContentStore content, BoundaryRules rules,
        CancellationToken ct = default) => SaveAsync(null, writer, content, rules, ct);
    public static Task AppendAsync(IAggregateReader reader, IAggregateWriter writer, IImmutableContentStore content,
        BoundaryRules rules, CancellationToken ct = default) => SaveAsync(reader, writer, content, rules, ct);
    public static Task<DomainEvent> FreezeAsync(IImmutableContentStore content, BoundaryRules after,
        IReadOnlyList<IBoundaryMutationContent> changes, OperationProvenance operation, long sequence, CancellationToken ct = default) =>
        FreezeAsync(content, after, new BoundaryMutationContent(changes), operation, sequence, ct);
    public static async Task<DomainEvent> FreezeAsync(IImmutableContentStore content, BoundaryRules after,
        BoundaryMutationContent mutation, OperationProvenance operation, long sequence, CancellationToken ct = default)
    {
        var frozen = await BoundaryContentFreezer.FreezeAsync(content, after, mutation, ct);
        var response = await BoundaryResponses.FreezeAsync(content, after, operation.CommandKind, ct);
        var first = await FirstResponses.FreezeAsync(content, after.TenantId.ToString(), response, ct);
        var result = await content.WriteJsonAsync(after.TenantId.ToString(), Uuid.CreateVersion4(), "mutation-result-content.v1",
            new MutationResultContent(response.ResultSchema, response.Body), ct);
        return BoundaryFactFactory.Create(operation.CommandKind, frozen.Header, sequence, operation,
            frozen.Change, frozen.Authority, first, result, mutation);
    }
    static async Task SaveAsync(IAggregateReader? reader, IAggregateWriter writer, IImmutableContentStore content,
        BoundaryRules rules, CancellationToken ct)
    {
        if (rules.PendingChanges.Count == 0)
            return;
        var changes = rules.PendingChanges.ToArray();
        var current = new BoundaryRules(rules.TenantId, rules.Id);
        foreach (var change in rules.AppliedChanges.Take(rules.AppliedChanges.Count - changes.Length))
            current.Apply(change);
        current.ClearPendingChanges();
        var owner = new SystemBoundary(rules.TenantId, rules.Id);
        if (reader is not null)
            owner = await reader.HydrateAsync(owner, ct);
        if (owner.Header is { } prior && current.Header(prior.Content) != prior || owner.Header is null && current.IsCreated)
            throw new InvalidOperationException("The boundary fixture preparation has another native source cut.");
        foreach (var change in changes)
        {
            var metadata = Metadata(change);
            var command = metadata.Command ?? Uuid.CreateVersion5(owner.Id, "fixture:" + metadata.Kind + ":" + AuthoredIntentDigest.Compute(change));
            if (change is BoundarySuccessorProposedContent successor)
                command = rules.SuccessorCommand(successor.DraftVersionId);
            var gate = change is BoundarySuccessorProposedContent ? current.Revision : metadata.Gate;
            var operation = OwnerProvenance.For(owner, command, metadata.Kind, ActorReference.ForMember(metadata.Member, metadata.Display),
                owner.Id.ToString(), gate is { } expected ? unchecked((ulong)expected) : null,
                AuthoredIntentDigest.Compute(change), metadata.At);
            var before = owner.Header is { } header ? current.Authority(header) : null;
            current.Apply(change);
            var mutation = new BoundaryMutationContent([change], rules.WaiversFor(change));
            var fact = await FreezeAsync(content, current, mutation, operation, owner.NativeSequence + 1, ct);
            var result = owner.Append(fact, owner.NativeSequence, owner.CommittedStreamPosition,
                mutation, before, current.Authority(((IBoundaryFact)fact).Header));
            Assert.True(result.IsSuccess, result.Error?.Message);
            await writer.SaveAsync(owner, new RequestDispatchContext(RequestActor.System), ct);
        }
        if (ContentDigest.OfJson(current.CurrentContent!) != ContentDigest.OfJson(rules.CurrentContent!) || current.Revision != rules.Revision)
            throw new InvalidOperationException("The boundary fixture did not publish all prepared changes.");
        rules.ClearPendingChanges();
        rules.SourcePhysicalPosition = owner.CommittedStreamPosition;
    }
    static SeedMetadata Metadata(IBoundaryMutationContent change) => change switch
    {
        BoundaryDraftCreatedContent item => new(nameof(CreateBoundary), item.AuthorMemberId, item.AuthorDisplay, item.ChangedAt, null, item.BoundaryId),
        BoundaryDraftRevisedContent item => new(nameof(ReviseBoundaryDraft), item.AuthorMemberId, item.AuthorDisplay, item.ChangedAt, item.Revision - 1, null),
        BoundarySuccessorProposedContent item => new(nameof(ProposeBoundarySuccessor), item.AuthorMemberId, item.AuthorDisplay, item.ChangedAt, null, null),
        BoundaryReviewedContent item => new(nameof(ReviewBoundary), item.ActorMemberId, item.ActorDisplay, item.DecidedAt, item.Revision, item.DecisionId),
        BoundaryApprovedContent item => new(nameof(ApproveBoundary), item.ActorMemberId, item.ActorDisplay, item.DecidedAt, item.Revision, item.ApprovalDecisionId),
        BoundaryDraftDiscardedContent item => new(nameof(DiscardBoundaryDraft), item.ActorMemberId, item.ActorDisplay, item.DiscardedAt, item.Revision, null),
        ResponsibilityAssigned item => new(nameof(AssignResponsibility), item.AssignedByMemberId, item.AssignedByDisplay, item.AssignedAt, item.Scope.Revision, item.AssignmentId),
        ResponsibilityRevoked item => new(nameof(RevokeResponsibility), item.RevokedByMemberId, item.RevokedByDisplay, item.RevokedAt, item.Scope.Revision, null),
        _ => throw new InvalidOperationException("The boundary fixture has another mutation kind."),
    };
    sealed record SeedMetadata(string Kind, Uuid Member, string Display, DateTimeOffset At, long? Gate, Uuid? Command);
}
