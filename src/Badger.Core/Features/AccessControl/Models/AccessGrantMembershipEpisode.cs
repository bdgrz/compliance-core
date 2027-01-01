using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

sealed record AccessGrantMembershipEpisode(Uuid GrantId, Uuid? MembershipEpisodeId);
