using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

sealed record RolePermissionEdge(Uuid RoleId, string Permission);
