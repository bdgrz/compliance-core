using Cntryl.Portia;
using Badger.Features.Providers.Contracts;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Queries;

/// <summary>Evaluates recorded due diligence and assurance at <c>AsOf</c> (default: today, UTC).</summary>
[Discriminator("bdgrz.provider.assurance_coverage.get", 1)]
public sealed record GetProviderAssuranceCoverage(Uuid TenantId, Uuid ProviderId, DateOnly? AsOf = null)
    : IReadOnlyRequest, IRequest<ProviderAssuranceCoverageView>, IProviderRequest, ICallable;
