using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Providers.Contracts;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Queries;

[Discriminator("bdgrz.provider.coverage_gaps.list", 1)]
public sealed record ListProviderCoverageGaps(Uuid TenantId, Uuid ProviderId,
    int? Limit = null, string? Cursor = null) : IReadOnlyRequest, IRequest<Page<ProviderCoverageGapView>>,
    IProviderRequest, ICallable;
