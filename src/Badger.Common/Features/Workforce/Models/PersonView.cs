using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Workforce.Models;

/// <summary>
///     A manually recorded workforce person. The source is the tenant's governed roster.
///     <c>MemberLinks</c> holds every platform member the person is currently linked to; a link never
///     grants access. A person can hold several links, so a reader matches any of them and never picks one.
/// </summary>
public sealed record PersonView(Uuid TenantId, Uuid PersonId, long Revision,
    string DisplayName, string? WorkEmail, string SourceKind,
    ActorReference LastChangedBy, DateTimeOffset LastChangedAt,
    PersonalContactDetails? PersonalContact = null, bool RestrictedFieldsRedacted = false,
    IReadOnlyList<PersonMemberLink>? MemberLinks = null)
{
    /// <summary>Whether the platform user is one of the members this person is linked to.</summary>
    public bool IsLinkedTo(Uuid userId) => userId != Uuid.Empty && (MemberLinks ?? []).Any(link => link.UserId == userId);

    /// <summary>Every linked platform user, in the stored link order.</summary>
    public IReadOnlyList<Uuid> GetLinkedUserIds() => [.. (MemberLinks ?? []).Select(static link => link.UserId)];
}
