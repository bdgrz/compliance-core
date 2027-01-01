using Cntryl.Portia;
using Badger.Features.Providers.Contracts;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Queries;

[Discriminator("bdgrz.provider.coverage_gap.get", 1)]
public sealed record GetProviderCoverageGap(Uuid TenantId, Uuid ProviderId, Uuid GapId)
    : IReadOnlyRequest, IRequest<ProviderCoverageGapView>, IProviderRequest, ICallable;
