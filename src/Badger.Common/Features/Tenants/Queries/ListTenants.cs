using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
namespace Badger.Features.Tenants.Queries;

/// <summary>
///     Lists projected organization metadata for a platform operator, including provisioning and
///     suspended organizations. Results may lag the tenant event stream.
/// </summary>
[Discriminator("bdgrz.platform.tenant.list", 1)]
public sealed record ListTenants(int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<TenantView>>, ICallable, IPlatformOperatorRequest;
