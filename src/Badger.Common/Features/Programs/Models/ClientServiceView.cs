using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Programs.Models;

public sealed record ClientServiceView(Uuid TenantId, Uuid ServiceId, long Revision,
    string Name, string Purpose, string OwnerReference, string Status,
    Uuid LastChangedByMemberId, string LastChangedByDisplay, DateTimeOffset LastChangedAt,
    Uuid? ProgramId = null)
{
    public ActorReference LastChangedBy => ActorReference.ForMember(
        LastChangedByMemberId, LastChangedByDisplay);
}
