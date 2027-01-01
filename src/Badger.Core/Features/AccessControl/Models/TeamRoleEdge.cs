using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

sealed record TeamRoleEdge(Uuid TeamId, Uuid RoleId, AccessGrantScope? Scope = null);
