using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.Proofs.Models;

namespace Badger.Features.PolicyDistribution.Events;

/// <summary>A source-attributed workforce amendment; the frozen launch roster remains unchanged.</summary>
[Discriminator("bdgrz.policy-campaign.workforce-audience-amended", 1)]
public sealed record PolicyCampaignWorkforceAudienceAmended(Uuid TenantId, Uuid CampaignId, long Revision,
    long Reconciliation, NativeFactReference WorkforceFact, CampaignAudienceAmendment Amendment,
    ActorReference Actor, DateTimeOffset AmendedAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
