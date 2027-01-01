using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Tenants.Models;
namespace Badger.Features.Tenants.Queries;

[Discriminator("bdgrz.tenant-member.list", 1)]
public sealed record ListTenantMembers(Uuid TenantId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<TenantMembershipView>>, ICallable;
