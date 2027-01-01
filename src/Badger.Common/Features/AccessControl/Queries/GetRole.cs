using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Queries;

/// <summary>Reads one role by id.</summary>
[Discriminator("bdgrz.rbac.role.get", 1)]
public sealed record GetRole(Uuid TenantId, Uuid RoleId) : IReadOnlyRequest, IRequest<RoleView>, ITenantAccessRequest, ICallable;
