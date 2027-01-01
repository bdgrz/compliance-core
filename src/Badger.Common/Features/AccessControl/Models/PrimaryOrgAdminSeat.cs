using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record PrimaryOrgAdminSeat(Uuid UserId, Uuid MembershipEpisodeId, Uuid DesignationId, bool IsDesignated);
