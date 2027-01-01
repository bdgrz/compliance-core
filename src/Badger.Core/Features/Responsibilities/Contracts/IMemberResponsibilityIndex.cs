using Cntryl.Portia;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Responsibilities.Contracts;

public interface IMemberResponsibilityIndex
{
    ValueTask<IReadOnlyList<ResponsibilityAssignmentView>> GetAsync(Uuid tenantId,
        Uuid memberId, CancellationToken ct = default);
}

public interface IMemberResponsibilityProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
