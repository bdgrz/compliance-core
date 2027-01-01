using Cntryl.Portia;
namespace Badger.Features.Tenants.Contracts;

public interface IPlatformOperatorAccess
{
    ValueTask<bool> IsOperatorAsync(Uuid userId, CancellationToken ct = default);
}
