using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Examinations.Models;

sealed record ApplicationRetirementSourceContent(Uuid TenantId, Uuid ApplicationId,
    long Revision, DateTimeOffset EffectiveAt, string Reason, Uuid? MergedIntoApplicationId,
    long? MergedIntoApplicationRevision, Uuid LastChangedByMemberId,
    string LastChangedByDisplay, ActorReference Actor, DateTimeOffset LastChangedAt);
