using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Controls.Models;

public sealed record ControlWriteActor(Uuid MemberId, string Display)
{
    public ActorReference Snapshot => ActorReference.ForMember(MemberId, Display);
}
