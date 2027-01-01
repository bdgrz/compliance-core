using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
namespace Badger.Features.PolicyDistribution.Events;

/// <summary>A bounded exception that counts the person as excepted until it expires, applied to the participant owner.</summary>
[Discriminator("bdgrz.policy_campaign.waiver.approved", 2)]
public sealed record CampaignWaiverApproved(Uuid TenantId, Uuid CampaignId,
    Uuid WaiverId, Uuid PersonId, string Reason, DateOnly ExpiresOn,
    ActorReference Approver, Uuid ApproverMemberId, DateTimeOffset ApprovedAt, OperationProvenance Operation,
    ImmutableContentRef Intent, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
