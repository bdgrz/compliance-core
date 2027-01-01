using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record TeamMemberView(Uuid TeamId, Uuid MemberId, Uuid? UserId = null,
    string? DisplayName = null, string? VerifiedEmailAddress = null);
