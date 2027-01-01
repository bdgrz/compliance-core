using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
namespace Badger.Features.AccessControl.Models;

public sealed record MemberAccessEdge(Uuid TeamId, Uuid RoleId,
    IReadOnlyList<string> Permissions, AccessGrantScope? Scope = null);
