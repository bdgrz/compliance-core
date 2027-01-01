using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Providers.Contracts;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Queries;

[Discriminator("bdgrz.provider.assurance_reports.list", 1)]
public sealed record ListProviderAssuranceReports(Uuid TenantId, Uuid ProviderId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<AssuranceReportView>>, IProviderRequest, ICallable;
