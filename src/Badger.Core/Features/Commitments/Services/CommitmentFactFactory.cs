using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Commitments.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Commitments.Commands;
using Badger.Features.Commitments.Events;
using Badger.Features.Commitments.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.Responsibilities.Events;
namespace Badger.Features.Commitments.Services;

public static class CommitmentFactFactory
{
    public static DomainEvent Create(string kind, CommitmentAuthorityHeader header, long sequence, OperationProvenance operation,
        ImmutableContentRef change, ImmutableContentRef authority, ImmutableContentRef first, ImmutableContentRef result,
        CommitmentMutationContent mutation) => kind switch
        {
            nameof(CreateCommitmentDraft) => CommitmentDraftCreated(header, sequence, operation, change, authority, first, result, mutation),
            nameof(ReviseCommitmentDraft) => CommitmentDraftRevised(header, sequence, operation, change, authority, first, result, mutation),
            nameof(ReviewCommitmentDraft) => CommitmentReviewed(header, sequence, operation, change, authority, first, result, mutation),
            nameof(ApproveCommitmentDraft) => CommitmentApproved(header, sequence, operation, change, authority, first, result, mutation),
            nameof(RetireCommitment) => CommitmentRetired(header, sequence, operation, change, authority, first, result, mutation),
            nameof(AssignResponsibility) => ResponsibilityAssigned(header, sequence, operation, change, authority, first, result, mutation),
            nameof(RevokeResponsibility) => ResponsibilityRevoked(header, sequence, operation, change, authority, first, result, mutation),
            _ => throw new InvalidOperationException("The commitment command kind is not selected."),
        };
    static T Selected<T>(CommitmentMutationContent mutation) where T : class, ICommitmentMutationContent =>
        (mutation.Changes.Count == 0 ? mutation.Receipt as T : mutation.Changes.OfType<T>().SingleOrDefault())
        ?? throw new InvalidOperationException("The commitment command has another exact prepared content kind.");
    static CommitmentDraftCreated CommitmentDraftCreated(CommitmentAuthorityHeader header, long sequence, OperationProvenance operation,
        ImmutableContentRef change, ImmutableContentRef authority, ImmutableContentRef first, ImmutableContentRef result,
        CommitmentMutationContent mutation)
    {
        var data = Selected<CommitmentDraftCreatedContent>(mutation);
        return new(data.TenantId, data.ProgramId, data.DraftId, data.CreateRequestId, data.ServiceId, data.Kind, data.Identifier, header.Content, data.SourceReference, data.ActorMemberId, data.ActorDisplay, data.ChangedAt)
        {
            Operation = operation,
            Header = header,
            Change = change,
            Authority = authority,
            NativeSequence = sequence,
            ChangeCount = mutation.Changes.Count,
            FirstResponse = first,
            OperationResult = result,
            StoredActor = data.StoredActor,
            ProviderId = data.ProviderId,
        };
    }
    static CommitmentDraftRevised CommitmentDraftRevised(CommitmentAuthorityHeader header, long sequence, OperationProvenance operation,
        ImmutableContentRef change, ImmutableContentRef authority, ImmutableContentRef first, ImmutableContentRef result,
        CommitmentMutationContent mutation)
    {
        var data = Selected<CommitmentDraftRevisedContent>(mutation);
        return new(data.TenantId, data.ProgramId, data.DraftId, data.Revision, header.Content, data.SourceReference, data.ActorMemberId, data.ActorDisplay, data.ChangedAt)
        {
            Operation = operation,
            Header = header,
            Change = change,
            Authority = authority,
            NativeSequence = sequence,
            ChangeCount = mutation.Changes.Count,
            FirstResponse = first,
            OperationResult = result,
            StoredActor = data.StoredActor,
        };
    }
    static CommitmentReviewed CommitmentReviewed(CommitmentAuthorityHeader header, long sequence, OperationProvenance operation,
        ImmutableContentRef change, ImmutableContentRef authority, ImmutableContentRef first, ImmutableContentRef result,
        CommitmentMutationContent mutation)
    {
        var data = Selected<CommitmentReviewedContent>(mutation);
        return new(data.TenantId, data.ProgramId, data.DraftId, data.Revision, data.DecisionId, data.Outcome, data.Version, data.EffectiveFrom, data.ActorMemberId, data.ActorDisplay, data.DecidedAt, data.SeparationOfDutiesWaiverId, data.SourceVerification)
        {
            Operation = operation,
            Header = header,
            Change = change,
            Authority = authority,
            NativeSequence = sequence,
            ChangeCount = mutation.Changes.Count,
            FirstResponse = first,
            OperationResult = result,
            StoredActor = data.StoredActor,
        };
    }
    static CommitmentApproved CommitmentApproved(CommitmentAuthorityHeader header, long sequence, OperationProvenance operation,
        ImmutableContentRef change, ImmutableContentRef authority, ImmutableContentRef first, ImmutableContentRef result,
        CommitmentMutationContent mutation)
    {
        var data = Selected<CommitmentApprovedContent>(mutation);
        return new(data.TenantId, data.ProgramId, data.DraftId, data.Revision, data.DecisionId, data.AcceptedReviewDecisionId, data.Version, data.EffectiveFrom, data.ActorMemberId, data.ActorDisplay, data.DecidedAt, data.SeparationOfDutiesWaiverId)
        {
            Operation = operation,
            Header = header,
            Change = change,
            Authority = authority,
            NativeSequence = sequence,
            ChangeCount = mutation.Changes.Count,
            FirstResponse = first,
            OperationResult = result,
            StoredActor = data.StoredActor,
        };
    }
    static CommitmentRetired CommitmentRetired(CommitmentAuthorityHeader header, long sequence, OperationProvenance operation,
        ImmutableContentRef change, ImmutableContentRef authority, ImmutableContentRef first, ImmutableContentRef result,
        CommitmentMutationContent mutation)
    {
        var data = Selected<CommitmentRetiredContent>(mutation);
        return new(data.TenantId, data.ProgramId, data.SubjectId, data.Revision, data.ActorMemberId, data.ActorDisplay, data.EffectiveOn, data.OccurredAt)
        {
            Operation = operation,
            Header = header,
            Change = change,
            Authority = authority,
            NativeSequence = sequence,
            ChangeCount = mutation.Changes.Count,
            FirstResponse = first,
            OperationResult = result,
            StoredActor = data.StoredActor,
        };
    }
    static ResponsibilityAssigned ResponsibilityAssigned(CommitmentAuthorityHeader header, long sequence, OperationProvenance operation,
        ImmutableContentRef change, ImmutableContentRef authority, ImmutableContentRef first, ImmutableContentRef result,
        CommitmentMutationContent mutation)
    {
        var data = Selected<ResponsibilityAssigned>(mutation);
        return data with
        {
            Operation = operation,
            CommitmentHeader = header,
            Change = change,
            Authority = authority,
            NativeSequence = sequence,
            ChangeCount = mutation.Changes.Count,
            FirstResponse = first,
            OperationResult = result
        };
    }
    static ResponsibilityRevoked ResponsibilityRevoked(CommitmentAuthorityHeader header, long sequence, OperationProvenance operation,
        ImmutableContentRef change, ImmutableContentRef authority, ImmutableContentRef first, ImmutableContentRef result,
        CommitmentMutationContent mutation)
    {
        var data = Selected<ResponsibilityRevoked>(mutation);
        return data with
        {
            Operation = operation,
            CommitmentHeader = header,
            Change = change,
            Authority = authority,
            NativeSequence = sequence,
            ChangeCount = mutation.Changes.Count,
            FirstResponse = first,
            OperationResult = result
        };
    }
}
