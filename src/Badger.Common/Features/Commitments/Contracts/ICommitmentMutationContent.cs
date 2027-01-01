using System.Text.Json.Serialization;
using Badger.Features.Commitments.Events;
using Badger.Features.Commitments.Models;
using Badger.Features.Responsibilities.Events;
namespace Badger.Features.Commitments.Contracts;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$commitment_change")]
[JsonDerivedType(typeof(CommitmentDraftCreatedContent), "CommitmentDraftCreated")]
[JsonDerivedType(typeof(CommitmentDraftRevisedContent), "CommitmentDraftRevised")]
[JsonDerivedType(typeof(CommitmentReviewedContent), "CommitmentReviewed")]
[JsonDerivedType(typeof(CommitmentApprovedContent), "CommitmentApproved")]
[JsonDerivedType(typeof(CommitmentRetiredContent), "CommitmentRetired")]
[JsonDerivedType(typeof(ResponsibilityAssigned), "ResponsibilityAssigned")]
[JsonDerivedType(typeof(ResponsibilityRevoked), "ResponsibilityRevoked")]
public interface ICommitmentMutationContent { }
