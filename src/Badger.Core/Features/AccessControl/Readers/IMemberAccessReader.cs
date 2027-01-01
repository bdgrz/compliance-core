using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Readers;

public interface IMemberAccessReader
{
    ValueTask<IReadOnlyList<MemberAccessEdge>> ReadAsync(Uuid tenantId, Uuid memberId,
        CancellationToken ct = default);
}
