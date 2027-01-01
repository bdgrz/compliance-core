using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.PolicyDistribution.Events;

/// <summary>
///     The terminal closure of a campaign, appended by the closure process after every admitted participant result
///     was applied and every participant use was held. <paramref name="TotalsContent" /> is the complete
///     <see cref="CampaignTotalsView" />; <paramref name="ParticipantProofs" /> the complete participant proof list.
/// </summary>
[Discriminator("bdgrz.policy_campaign.closed", 2)]
public sealed record PolicyCampaignClosed(Uuid TenantId, Uuid CampaignId, DateOnly ClosedOn,
    string Rationale, ImmutableContentRef TotalsContent, ActorReference Actor, DateTimeOffset ClosedAt,
    OperationProvenance Operation, long AudienceGeneration, ImmutableContentRef ParticipantProofs,
    ImmutableContentRef Intent, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
