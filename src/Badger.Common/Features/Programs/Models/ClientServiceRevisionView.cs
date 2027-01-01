using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Programs.Models;

public sealed record ClientServiceRevisionView(Uuid ServiceId, long Revision,
    string Name, string Purpose, string OwnerReference, string Status,
    string? RetirementRationale, Uuid ActorMemberId, string ActorDisplay,
    DateTimeOffset ChangedAt, Uuid? ProgramId = null)
{
    public ActorReference Actor => ActorReference.ForMember(ActorMemberId, ActorDisplay);
}
