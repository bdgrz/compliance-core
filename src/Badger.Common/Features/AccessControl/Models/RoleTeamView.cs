using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record RoleTeamView(Uuid RoleId, Uuid TeamId, Uuid AssignmentId, ulong Revision, AccessGrantScope? Scope = null);
