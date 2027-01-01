using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Providers.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Providers.Queries;
using Badger.Features.Providers.Readers;
namespace Badger.Features.Providers.Handlers;

public sealed class GetProviderCoverageGapHandler(IAssuranceReader directory,
    AssuranceReferences references, AssuranceReadConsistency consistency,
    AssuranceDisclosure disclosure)
    : IRequestHandler<GetProviderCoverageGap, ProviderCoverageGapView>
{
    public async ValueTask<Result<ProviderCoverageGapView>> HandleAsync(
        IRequestContext<GetProviderCoverageGap> context, CancellationToken ct)
    {
        var request = context.Request;
        var provider = await references.ProviderAsync(request.TenantId, request.ProviderId, ct)
            .ConfigureAwait(false);
        if (!provider.IsSuccess)
            return Result<ProviderCoverageGapView>.Failure(provider.Error);
        var fence = await consistency.CaptureFenceAsync(request.TenantId, ct).ConfigureAwait(false);
        if (!fence.IsSuccess)
            return Result<ProviderCoverageGapView>.Failure(fence.Error);
        var gap = await directory.GetCoverageGapAsync(request.TenantId, request.ProviderId, request.GapId, ct)
            .ConfigureAwait(false);
        if (gap is null || gap.ProviderId != request.ProviderId || gap.TenantId != request.TenantId)
            return Result<ProviderCoverageGapView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The provider coverage gap was not found."));
        var unchanged = await consistency.ConfirmUnchangedAndCaughtUpAsync(request.TenantId,
            fence.Value, ct).ConfigureAwait(false);
        if (!unchanged.IsSuccess)
            return Result<ProviderCoverageGapView>.Failure(unchanged.Error);
        return await disclosure.CanReadRestrictedAsync(context, ct).ConfigureAwait(false)
            ? Result<ProviderCoverageGapView>.Success(gap)
            : Result<ProviderCoverageGapView>.Success(ProviderCoverageGapRules.Redact(gap));
    }
}
