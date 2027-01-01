using System.Text.Json.Serialization;
using Badger.Features.Boundaries.Events;
using Badger.Features.Boundaries.Models;
using Badger.Features.Responsibilities.Events;
namespace Badger.Features.Boundaries.Contracts;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$boundary_change")]
[JsonDerivedType(typeof(BoundaryDraftCreatedContent), "BoundaryDraftCreated")]
[JsonDerivedType(typeof(BoundaryDraftRevisedContent), "BoundaryDraftRevised")]
[JsonDerivedType(typeof(BoundaryReviewedContent), "BoundaryReviewed")]
[JsonDerivedType(typeof(BoundaryApprovedContent), "BoundaryApproved")]
[JsonDerivedType(typeof(BoundaryDraftDiscardedContent), "BoundaryDraftDiscarded")]
[JsonDerivedType(typeof(BoundarySuccessorProposedContent), "BoundarySuccessorProposed")]
[JsonDerivedType(typeof(ResponsibilityAssigned), "ResponsibilityAssigned")]
[JsonDerivedType(typeof(ResponsibilityRevoked), "ResponsibilityRevoked")]
public interface IBoundaryMutationContent { }
