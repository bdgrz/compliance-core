using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

sealed record TeamMemberEdge(Uuid TeamId, Uuid MemberId, Uuid MembershipEpisodeId = default);
