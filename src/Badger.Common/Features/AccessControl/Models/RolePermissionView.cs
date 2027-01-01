using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record RolePermissionView(Uuid RoleId, string Permission, Uuid AssignmentId, ulong Revision);
