using Cntryl.Portia;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Controls.Models;

/// <summary>
///     A workforce person owning one exact control revision, with every member the person is linked
///     to, sorted by identity. A designation records the snapshot; a decision passes the person's
///     current links. Any of these members is the owner for separation of duties.
/// </summary>
public sealed record ControlPersonOwner(Uuid PersonId, IReadOnlyList<Uuid> LinkedMemberIds,
    Uuid DesignationId = default)
{
    public bool Equals(ControlPersonOwner? other) => other is not null && PersonId == other.PersonId &&
        DesignationId == other.DesignationId && LinkedMemberIds.SequenceEqual(other.LinkedMemberIds);

    public override int GetHashCode() => HashCode.Combine(PersonId, DesignationId);
}
