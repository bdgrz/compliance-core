using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.PolicyDistribution.Queries;

[Discriminator("bdgrz.campaign.amendments.list", 1)]
public sealed record ListCampaignAmendments(Uuid TenantId, Uuid ProgramId, Uuid CampaignId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<CampaignAmendmentView>>, IProgramScopedRequest, ICallable;
