using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessReviews.Events;

/// <summary>A campaign responsibility was changed after its launch-frozen owner lost eligibility.</summary>
[Discriminator("bdgrz.access_review.responsibility.reassigned", 2)]
public sealed record AccessReviewResponsibilityReassigned(Uuid TenantId, Uuid CampaignId, Uuid ItemId, long Revision,
    ImmutableContentRef ReassignmentContent, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
