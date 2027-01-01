using Cntryl.Portia;
namespace Badger.Features.AccessControl.Authorizers;

public interface IPermissionAuthorizer
{
    ValueTask<bool> IsAllowedAsync(
        Uuid tenantId,
        Uuid userId,
        Uuid memberId,
        string permission,
        CancellationToken ct = default);
}
