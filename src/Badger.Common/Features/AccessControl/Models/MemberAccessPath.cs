using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record MemberAccessPath(Uuid TeamId, string TeamName,
    Uuid RoleId, string RoleName, IReadOnlyList<string> Permissions, AccessGrantScope? Scope = null);
