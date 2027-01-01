using Cntryl.Portia;
using Badger.Features.Tenants.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Tenants.Commands;
namespace Badger.Features.Tenants.Handlers;

public sealed class ReactivateTenantHandler(TenantLifecycleOperations operations) : IRequestHandler<ReactivateTenant, UnitResult>
{
    public async ValueTask<Result<UnitResult>> HandleAsync(IRequestContext<ReactivateTenant> context, CancellationToken ct)
    {
        var request = context.Request;
        var result = await operations.ExecuteAsync(context, request.TenantId, request.CommandId, nameof(ReactivateTenant),
            request.Reason, null, ct).ConfigureAwait(false);
        return result.IsSuccess ? Result<UnitResult>.Success(new UnitResult()) : Result<UnitResult>.Failure(result.Error!);
    }
}
