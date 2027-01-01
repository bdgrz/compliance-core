using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Boundaries.Models;

public sealed record BoundaryWriteActor(Uuid MemberId, string Display)
{
    public ActorReference Snapshot => ActorReference.ForMember(MemberId, Display);
}
