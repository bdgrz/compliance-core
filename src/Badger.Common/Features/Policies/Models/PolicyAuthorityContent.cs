using Cntryl.Portia;
namespace Badger.Features.Policies.Models;

public sealed record PolicyAuthorityContent(PolicyAuthorityHeader Header, IReadOnlyList<Uuid> PendingAuthorMemberIds,
    int CurrentApplicabilityCount, bool HasAccountableOwner);
