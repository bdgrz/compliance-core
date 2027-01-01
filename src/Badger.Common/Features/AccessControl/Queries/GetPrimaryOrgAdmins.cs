using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Cntryl.Portia;
namespace Badger.Features.AccessControl.Queries;

[Discriminator("bdgrz.rbac.primary-org-admins.get", 1)]
public sealed record GetPrimaryOrgAdmins(Uuid TenantId) : IReadOnlyRequest, IRequest<PrimaryOrgAdminsView>, IRbacManagementRequest, ICallable;
