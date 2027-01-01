using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.PolicyDistribution.Events;

/// <summary>
///     A reconciliation against a later roster snapshot. The frozen launch audience is never edited; a
///     reconciliation with no changes still records its snapshot. <paramref name="AmendmentsManifest" /> holds
///     the complete list of <see cref="CampaignAudienceAmendment" /> in order.
/// </summary>
[Discriminator("bdgrz.policy_campaign.audience.amended", 2)]
public sealed record PolicyCampaignAudienceAmended(Uuid TenantId, Uuid CampaignId,
    long Reconciliation, int Batch, Uuid RosterSnapshotId, string RosterContentSha256,
    DateOnly ObservedOn, ImmutableContentRef AmendmentsManifest,
    ActorReference Actor, DateTimeOffset AmendedAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
