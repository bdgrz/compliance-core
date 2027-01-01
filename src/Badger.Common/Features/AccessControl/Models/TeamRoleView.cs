using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record TeamRoleView(Uuid TeamId, Uuid RoleId, Uuid AssignmentId, ulong Revision, AccessGrantScope? Scope = null);
