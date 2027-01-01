using Cntryl.Portia;
namespace Badger.Features.Programs.Contracts;

public interface IClientServiceActivity
{
    ValueTask<bool> IsActiveAsync(Uuid tenantId, Uuid programId, Uuid serviceId,
        CancellationToken ct = default);
}
