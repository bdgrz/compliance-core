using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Providers.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Providers.Queries;
using Badger.Features.Providers.Readers;
namespace Badger.Features.Providers.Handlers;

/// <summary>
///     Evaluates the complete report and review history of the provider from the assurance directory. The read
///     fails closed and transient while the directory is behind its source, so it never evaluates a partial history.
/// </summary>
public sealed class GetProviderAssuranceCoverageHandler(AssuranceHistoryReader history, AssuranceReferences references,
    TimeProvider clock) : IRequestHandler<GetProviderAssuranceCoverage, ProviderAssuranceCoverageView>
{
    public async ValueTask<Result<ProviderAssuranceCoverageView>> HandleAsync(
        IRequestContext<GetProviderAssuranceCoverage> context, CancellationToken ct)
    {
        var request = context.Request;
        var provider = await references.ProviderAsync(request.TenantId, request.ProviderId, ct).ConfigureAwait(false);
        if (!provider.IsSuccess)
            return Result<ProviderAssuranceCoverageView>.Failure(provider.Error);
        var source = await history.ReadAsync(request.TenantId, request.ProviderId, ct).ConfigureAwait(false);
        if (!source.IsSuccess)
            return Result<ProviderAssuranceCoverageView>.Failure(source.Error);
        var asOf = request.AsOf ?? DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        return Result<ProviderAssuranceCoverageView>.Success(ProviderAssuranceCoverage.Evaluate(provider.Value,
            source.Value.Reports, source.Value.Reviews, asOf));
    }
}
