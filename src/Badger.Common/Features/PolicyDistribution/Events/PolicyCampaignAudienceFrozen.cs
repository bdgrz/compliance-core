using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.PolicyDistribution.Events;

/// <summary>
///     The complete frozen launch audience. <paramref name="EntriesManifest" /> holds every
///     <see cref="CampaignAudienceEntry" /> in canonical person order, with no count cap.
/// </summary>
[Discriminator("bdgrz.policy_campaign.audience.frozen", 2)]
public sealed record PolicyCampaignAudienceFrozen(Uuid TenantId, Uuid CampaignId, int Batch,
    ImmutableContentRef EntriesManifest, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
