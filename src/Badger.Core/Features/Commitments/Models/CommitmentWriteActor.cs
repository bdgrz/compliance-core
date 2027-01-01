using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Commitments.Models;

public sealed record CommitmentWriteActor(Uuid MemberId, string Display)
{
    public ActorReference Snapshot => ActorReference.ForMember(MemberId, Display);
}
