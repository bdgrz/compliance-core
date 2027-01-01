using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Tenants.Models;
namespace Badger.Features.Tenants.Queries;

[Discriminator("bdgrz.tenant-invitation.list", 1)]
public sealed record ListTenantInvitations(Uuid TenantId, int? Limit = null,
    string? Cursor = null, string? EmailAddress = null)
    : IReadOnlyRequest, IRequest<Page<TenantInvitationView>>, IRbacManagementRequest, ICallable;
