using System.Text.Json.Serialization;
using Badger.Features.Controls.Events;
using Badger.Features.Controls.Models;
using Badger.Features.Responsibilities.Events;
namespace Badger.Features.Controls.Contracts;

/// <summary>Closed business change payloads applied within one native Control owner acceptance.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$control_change")]
[JsonDerivedType(typeof(ControlDraftCreatedContent), "ControlDraftCreated")]
[JsonDerivedType(typeof(ControlDraftRevisedContent), "ControlDraftRevised")]
[JsonDerivedType(typeof(ControlDraftDiscardedContent), "ControlDraftDiscarded")]
[JsonDerivedType(typeof(ControlReviewedContent), "ControlReviewed")]
[JsonDerivedType(typeof(ControlApprovedContent), "ControlApproved")]
[JsonDerivedType(typeof(ControlSuccessorProposedContent), "ControlSuccessorProposed")]
[JsonDerivedType(typeof(ControlRetirementProposedContent), "ControlRetirementProposed")]
[JsonDerivedType(typeof(ControlRetiredContent), "ControlRetired")]
[JsonDerivedType(typeof(ControlProposalWithdrawnContent), "ControlProposalWithdrawn")]
[JsonDerivedType(typeof(ControlOwnerPersonDesignatedContent), "ControlOwnerPersonDesignated")]
[JsonDerivedType(typeof(ResponsibilityAssigned), "ResponsibilityAssigned")]
[JsonDerivedType(typeof(ResponsibilityRevoked), "ResponsibilityRevoked")]
public interface IControlMutationContent { }
