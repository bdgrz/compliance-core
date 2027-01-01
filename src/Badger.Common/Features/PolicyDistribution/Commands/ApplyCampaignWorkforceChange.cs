using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Contracts;

namespace Badger.Features.PolicyDistribution.Commands;

/// <summary>Internal source-bound reconciliation of one person's inclusion in one campaign.</summary>
[Discriminator("bdgrz.policy-campaign.workforce-change.apply", 1)]
public sealed record ApplyCampaignWorkforceChange(Uuid TenantId, Uuid ProgramId, Uuid CampaignId,
    NativeFactReference Source) : IRequest, IPolicyCampaignReceiver;
