using Cntryl.Portia;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Responsibilities.Readers;

public interface IResponsibilitySetDirectory
{
    ValueTask<ResponsibilitySetView?> GetAsync(Uuid tenantId, ResponsibilityScope scope,
        CancellationToken ct = default);
}

public interface IResponsibilitySetProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
